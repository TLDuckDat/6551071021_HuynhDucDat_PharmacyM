using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PharmacyManagement.Data;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Xử lý nghiệp vụ đổi trả hàng một phần hoàn tồn chính xác về đúng lô gốc trong 1 SQLite Transaction (UC-03, BR-09, BR-10).
/// </summary>
public class SalesReturnService
{
    public const double MaxStandardReturnHours = 48.0;

    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly InvoiceRepository _invoiceRepository;
    private readonly SalesReturnRepository _salesReturnRepository;
    private readonly MedicineRepository _medicineRepository;
    private readonly CashShiftRepository _shiftRepository;
    private readonly TaxRoundingService _taxRoundingService;
    private readonly AuthService _authService;

    public SalesReturnService(
        SqliteConnectionFactory connectionFactory,
        InvoiceRepository invoiceRepository,
        SalesReturnRepository salesReturnRepository,
        MedicineRepository medicineRepository,
        CashShiftRepository shiftRepository,
        TaxRoundingService taxRoundingService,
        AuthService authService)
    {
        _connectionFactory = connectionFactory;
        _invoiceRepository = invoiceRepository;
        _salesReturnRepository = salesReturnRepository;
        _medicineRepository = medicineRepository;
        _shiftRepository = shiftRepository;
        _taxRoundingService = taxRoundingService;
        _authService = authService;
    }

    /// <summary>Kiểm tra hóa đơn đã vượt quá thời hạn đổi trả quy định 48 giờ hay chưa (BR-09)</summary>
    public bool IsOver48Hours(string createdAtIso, DateTime? now = null)
    {
        if (!DateTime.TryParseExact(createdAtIso, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdAt)
            && !DateTime.TryParse(createdAtIso, out createdAt))
        {
            return false;
        }

        return ((now ?? DateTime.Now) - createdAt).TotalHours > MaxStandardReturnHours;
    }

    public async Task<SalesReturnResultDto> ProcessReturnAsync(SalesReturnRequestDto request, DateTime? referenceNow = null)
    {
        var validLines = request.Lines.Where(l => l.QtyBaseToReturn > 0).ToList();
        if (validLines.Count == 0)
        {
            return new SalesReturnResultDto
            {
                IsSuccess = false,
                ErrorMessage = "Vui lòng nhập số lượng trả lớn hơn 0 cho ít nhất một dòng sản phẩm."
            };
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return new SalesReturnResultDto
            {
                IsSuccess = false,
                ErrorMessage = "Bắt buộc nhập lý do đổi trả hàng."
            };
        }

        var originalInvoice = await _invoiceRepository.GetByIdAsync(request.OriginalInvoiceId);
        if (originalInvoice is null)
        {
            return new SalesReturnResultDto
            {
                IsSuccess = false,
                ErrorMessage = "Không tìm thấy hóa đơn gốc trong hệ thống."
            };
        }

        // UC-03 bước d & BR-09: Kiểm tra hạn đổi trả 48 giờ
        int approvedByUserId = request.RequestedByUserId;
        bool isOver48h = IsOver48Hours(originalInvoice.CreatedAt, referenceNow);
        if (isOver48h && !request.IsRequesterAdmin)
        {
            if (string.IsNullOrWhiteSpace(request.AdminApprovalPassword))
            {
                return new SalesReturnResultDto
                {
                    IsSuccess = false,
                    RequiresAdminApproval = true,
                    ErrorMessage = "Hóa đơn quá hạn đổi trả quy định (48h). Vui lòng nhập mật khẩu Admin để phê duyệt."
                };
            }

            var adminUser = await _authService.VerifyAdminPasswordAsync(request.AdminApprovalPassword);
            if (adminUser is null)
            {
                return new SalesReturnResultDto
                {
                    IsSuccess = false,
                    RequiresAdminApproval = true,
                    ErrorMessage = "Mật khẩu phê duyệt Admin không chính xác."
                };
            }

            approvedByUserId = adminUser.Id;
        }

        var refundMethod = string.Equals(request.RefundMethod, "Transfer", StringComparison.OrdinalIgnoreCase)
            ? "Transfer"
            : "Cash";

        await using var conn = await _connectionFactory.CreateSqliteConnectionAsync();
        await using var tx = conn.BeginTransaction(deferred: false); // BEGIN IMMEDIATE

        try
        {
            var openShift = await _shiftRepository.GetOpenShiftAsync(conn, tx);
            if (openShift is null)
            {
                await tx.RollbackAsync();
                return new SalesReturnResultDto
                {
                    IsSuccess = false,
                    ErrorMessage = "Chưa mở ca làm việc! Vui lòng mở ca trước khi lập phiếu đổi trả."
                };
            }

            var originalItems = (await _invoiceRepository.GetItemsByInvoiceIdAsync(originalInvoice.Id, conn, tx))
                .ToDictionary(x => x.Id);

            var returnItemsToInsert = new List<SalesReturnItem>();
            int restoredCount = 0;

            foreach (var line in validLines)
            {
                if (!originalItems.TryGetValue(line.OriginalInvoiceItemId, out var origItem))
                {
                    await tx.RollbackAsync();
                    return new SalesReturnResultDto
                    {
                        IsSuccess = false,
                        ErrorMessage = $"Dòng hóa đơn #{line.OriginalInvoiceItemId} không thuộc hóa đơn gốc."
                    };
                }

                // BR-09: Tổng số lượng cơ sở hoàn trả lũy kế không được vượt quá QtyBaseUnit đã mua
                int alreadyReturned = await _salesReturnRepository.GetTotalReturnedBaseQtyAsync(origItem.Id, conn, tx);
                int remainingReturnable = origItem.QtyBaseUnit - alreadyReturned;

                if (line.QtyBaseToReturn > remainingReturnable)
                {
                    await tx.RollbackAsync();
                    return new SalesReturnResultDto
                    {
                        IsSuccess = false,
                        ErrorMessage = $"Số lượng hoàn trả ({line.QtyBaseToReturn:N0}) vượt quá số lượng còn lại có thể trả ({remainingReturnable:N0})."
                    };
                }

                long lineRefundAmount = _taxRoundingService.CalculateProportionalRefund(
                    origItem.FinalAmount,
                    origItem.QtyBaseUnit,
                    line.QtyBaseToReturn,
                    alreadyReturned);

                returnItemsToInsert.Add(new SalesReturnItem
                {
                    OriginalInvoiceItemId = origItem.Id,
                    BatchId = origItem.BatchId, // Bắt buộc tham chiếu đúng lô gốc ban đầu
                    RestoreToStock = line.RestoreToStock,
                    QtyBaseReturned = line.QtyBaseToReturn,
                    RefundLineAmount = lineRefundAmount
                });

                // Nếu hàng còn nguyên vẹn: cộng hoàn tồn kho vào đúng BatchId ban đầu
                if (line.RestoreToStock)
                {
                    await _medicineRepository.RestoreBatchStockAsync(conn, tx, origItem.BatchId, line.QtyBaseToReturn);
                    restoredCount++;
                }
            }

            long totalRefund = returnItemsToInsert.Sum(x => x.RefundLineAmount);
            if (totalRefund <= 0)
            {
                await tx.RollbackAsync();
                return new SalesReturnResultDto
                {
                    IsSuccess = false,
                    ErrorMessage = "Tổng tiền hoàn trả phải lớn hơn 0."
                };
            }

            var salesReturn = new SalesReturn
            {
                OriginalInvoiceId = originalInvoice.Id,
                ShiftId = openShift.Id,
                ApprovedBy = approvedByUserId,
                CreatedAt = (referenceNow ?? DateTime.Now).ToString("yyyy-MM-ddTHH:mm:ss"),
                Reason = request.Reason.Trim(),
                RefundMethod = refundMethod,
                RefundAmount = totalRefund
            };

            int returnId = await _salesReturnRepository.InsertReturnWithItemsAsync(conn, tx, salesReturn, returnItemsToInsert);

            // Nếu chi hoàn bằng Tiền mặt: cập nhật CashRefundTotal của ca đang mở để đối soát lệch quỹ
            if (refundMethod == "Cash")
            {
                await _shiftRepository.AddCashRefundAsync(conn, tx, openShift.Id, totalRefund);
            }

            await tx.CommitAsync();

            return new SalesReturnResultDto
            {
                IsSuccess = true,
                CreatedReturnId = returnId,
                TotalRefundAmount = totalRefund,
                RestoredLineCount = restoredCount
            };
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return new SalesReturnResultDto
            {
                IsSuccess = false,
                ErrorMessage = $"Lỗi xử lý đổi trả hàng: {ex.Message}"
            };
        }
    }
}
