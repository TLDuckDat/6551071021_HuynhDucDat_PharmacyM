using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PharmacyManagement.Data;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Xử lý giao dịch thanh toán bán lẻ tại quầy POS theo chuẩn ACID (BEGIN IMMEDIATE) + FEFO + Optimistic Lock (BR-02, BR-04, BR-06, BR-07, BR-08).
/// </summary>
public class CheckoutService
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly CashShiftRepository _shiftRepository;
    private readonly MedicineRepository _medicineRepository;
    private readonly InvoiceRepository _invoiceRepository;
    private readonly FefoService _fefoService;
    private readonly TaxRoundingService _taxRoundingService;

    public CheckoutService(
        SqliteConnectionFactory connectionFactory,
        CashShiftRepository shiftRepository,
        MedicineRepository medicineRepository,
        InvoiceRepository invoiceRepository,
        FefoService fefoService,
        TaxRoundingService taxRoundingService)
    {
        _connectionFactory = connectionFactory;
        _shiftRepository = shiftRepository;
        _medicineRepository = medicineRepository;
        _invoiceRepository = invoiceRepository;
        _fefoService = fefoService;
        _taxRoundingService = taxRoundingService;
    }

    /// <summary>
    /// Thực thi thanh toán nguyên tử. Hỗ trợ truyền expectedBatchVersions từ ảnh chụp lúc preview POS
    /// để phát hiện xung đột Optimistic Lock (BR-08) nếu có phiên khác vừa trừ tồn kho.
    /// </summary>
    public async Task<CheckoutResultDto> ProcessCheckoutAsync(
        CheckoutRequestDto request,
        IReadOnlyDictionary<int, int>? expectedBatchVersions = null)
    {
        if (request.Lines.Count == 0)
        {
            return new CheckoutResultDto { IsSuccess = false, ErrorMessage = "Giỏ hàng đang trống! Vui lòng thêm thuốc trước khi thanh toán." };
        }

        // BR-04: Kiểm soát bắt buộc thuốc kê đơn (ETC)
        bool hasEtc = request.Lines.Any(l => string.Equals(l.Category, "ETC", StringComparison.OrdinalIgnoreCase));
        if (hasEtc && (string.IsNullOrWhiteSpace(request.CustomerName) || string.IsNullOrWhiteSpace(request.DoctorName)))
        {
            return new CheckoutResultDto
            {
                IsSuccess = false,
                ErrorMessage = "Giỏ hàng có thuốc kê đơn (ETC): bắt buộc nhập Tên bệnh nhân và Bác sĩ kê đơn."
            };
        }

        var paymentMethod = string.Equals(request.PaymentMethod, "Transfer", StringComparison.OrdinalIgnoreCase)
            ? "Transfer"
            : "Cash";

        string? copiedPrescriptionFullPath = null;
        string? storedPrescriptionRelPath = null;

        await using var conn = await _connectionFactory.CreateSqliteConnectionAsync();
        // BR-08: Mở giao dịch BEGIN IMMEDIATE (deferred: false) để giữ khóa ghi ngay lập tức
        await using var tx = conn.BeginTransaction(deferred: false);

        try
        {
            // BR-11: Bắt buộc có ca làm việc đang mở
            var openShift = await _shiftRepository.GetOpenShiftAsync(conn, tx);
            if (openShift is null)
            {
                await tx.RollbackAsync();
                return new CheckoutResultDto
                {
                    IsSuccess = false,
                    ErrorMessage = "Chưa mở ca làm việc! Vui lòng mở ca trước khi thực hiện thanh toán."
                };
            }

            var now = DateTime.Now;
            var invoiceCode = await _invoiceRepository.GenerateNextInvoiceCodeAsync(conn, tx, now);

            // Lưu bản sao ảnh đơn thuốc ETC vào thư mục cục bộ Data/Prescriptions/
            if (hasEtc && !string.IsNullOrWhiteSpace(request.SourcePrescriptionImagePath)
                && File.Exists(request.SourcePrescriptionImagePath))
            {
                var ext = Path.GetExtension(request.SourcePrescriptionImagePath);
                if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
                var safeFileName = $"{invoiceCode}_{Guid.NewGuid():N}{ext}";
                copiedPrescriptionFullPath = Path.Combine(_connectionFactory.PrescriptionsDirectory, safeFileName);
                File.Copy(request.SourcePrescriptionImagePath, copiedPrescriptionFullPath, overwrite: true);
                storedPrescriptionRelPath = Path.Combine("Data", "Prescriptions", safeFileName);
            }

            var invoiceItems = new List<InvoiceItem>();
            var receiptLines = new List<CheckoutReceiptLineDto>();

            // Theo dõi phiên bản lô đã được tăng ngay trong transaction hiện tại (nếu giỏ có 2 dòng cùng 1 thuốc)
            var inTxVersionDelta = new Dictionary<int, int>();

            foreach (var line in request.Lines)
            {
                if (line.Quantity <= 0 || line.ConversionRate <= 0)
                {
                    await tx.RollbackAsync();
                    CleanupCopiedFile(copiedPrescriptionFullPath);
                    return new CheckoutResultDto { IsSuccess = false, ErrorMessage = $"Số lượng không hợp lệ cho thuốc {line.MedicineName}." };
                }

                int requiredBaseQty = line.Quantity * line.ConversionRate;

                // Phân bổ lô FEFO nguyên tử trong cùng transaction
                var allocation = await _fefoService.AllocateAsync(line.MedicineId, requiredBaseQty, conn, tx);
                if (!allocation.IsSuccess)
                {
                    await tx.RollbackAsync();
                    CleanupCopiedFile(copiedPrescriptionFullPath);
                    return new CheckoutResultDto
                    {
                        IsSuccess = false,
                        ErrorMessage = $"{line.MedicineName}: {allocation.ErrorMessage}"
                    };
                }

                // BR-06: Tính thành tiền làm tròn về bội 100đ và phân bổ đều qua các lát lô FEFO
                var lineTax = _taxRoundingService.CalculateLine(line.Quantity, line.UnitSalePrice, line.VatRate);
                var sliceTaxes = _taxRoundingService.AllocateLineTaxAcrossSlices(
                    lineTax.FinalAmount,
                    line.VatRate,
                    allocation.Slices.Select(s => s.QtyBaseAllocated).ToList());

                // Tra cứu BaseUnit của thuốc phòng trường hợp tách lô tạo ra số lẻ không chia hết cho ConversionRate
                var units = (await _medicineRepository.GetUnitsByMedicineIdAsync(line.MedicineId, conn, tx)).ToList();
                var baseUnit = units.FirstOrDefault(u => u.IsBaseUnit) ?? units.FirstOrDefault(u => u.Id == line.UnitId);

                for (int i = 0; i < allocation.Slices.Count; i++)
                {
                    var slice = allocation.Slices[i];
                    var sliceTax = sliceTaxes[i];

                    // BR-08: Kiểm tra Optimistic Lock (so khớp với Version chụp lúc preview nếu có)
                    int expectedVersion = slice.BatchVersion;
                    if (expectedBatchVersions is not null && expectedBatchVersions.TryGetValue(slice.BatchId, out var previewVersion))
                    {
                        inTxVersionDelta.TryGetValue(slice.BatchId, out var delta);
                        expectedVersion = previewVersion + delta;
                    }

                    bool deducted = await _medicineRepository.DeductBatchStockAsync(
                        conn,
                        tx,
                        slice.BatchId,
                        slice.QtyBaseAllocated,
                        expectedVersion);

                    if (!deducted)
                    {
                        await tx.RollbackAsync();
                        CleanupCopiedFile(copiedPrescriptionFullPath);
                        return new CheckoutResultDto
                        {
                            IsSuccess = false,
                            IsConcurrencyConflict = true,
                            ErrorMessage = "Dữ liệu tồn kho vừa thay đổi, vui lòng tải lại giỏ hàng."
                        };
                    }

                    inTxVersionDelta[slice.BatchId] = inTxVersionDelta.GetValueOrDefault(slice.BatchId) + 1;

                    // Xác định UnitId & QtySold hợp lệ cho từng lát lô (đảm bảo QtySold > 0 & QtySold * Rate == QtyBaseUnit)
                    bool exactMultiple = slice.QtyBaseAllocated % line.ConversionRate == 0;
                    int itemUnitId = exactMultiple ? line.UnitId : (baseUnit?.Id ?? line.UnitId);
                    string itemUnitName = exactMultiple ? line.UnitName : (baseUnit?.UnitName ?? line.BaseUnitName);
                    int itemQtySold = exactMultiple ? (slice.QtyBaseAllocated / line.ConversionRate) : slice.QtyBaseAllocated;
                    long displayUnitPrice = exactMultiple
                        ? line.UnitSalePrice
                        : (itemQtySold > 0 ? sliceTax.FinalAmount / itemQtySold : 0);

                    invoiceItems.Add(new InvoiceItem
                    {
                        BatchId = slice.BatchId,
                        UnitId = itemUnitId,
                        QtySold = itemQtySold,
                        QtyBaseUnit = slice.QtyBaseAllocated,
                        VatRate = line.VatRate,
                        PreTaxAmount = sliceTax.PreTaxAmount,
                        VatAmount = sliceTax.VatAmount,
                        FinalAmount = sliceTax.FinalAmount,
                        UnitCostBase100 = slice.ImportPricePerBase100 // BR-07: Chụp nguyên giá vốn lịch sử của lô
                    });

                    receiptLines.Add(new CheckoutReceiptLineDto
                    {
                        MedicineName = line.MedicineName,
                        UnitName = itemUnitName,
                        QtySold = itemQtySold,
                        QtyBaseUnit = slice.QtyBaseAllocated,
                        BaseUnitName = line.BaseUnitName,
                        BatchNumber = slice.BatchNumber,
                        ExpiryDate = slice.ExpiryDate,
                        VatRate = line.VatRate,
                        UnitPrice = displayUnitPrice,
                        PreTaxAmount = sliceTax.PreTaxAmount,
                        VatAmount = sliceTax.VatAmount,
                        FinalAmount = sliceTax.FinalAmount
                    });
                }
            }

            long totalPreTax = invoiceItems.Sum(x => x.PreTaxAmount);
            long totalVat = invoiceItems.Sum(x => x.VatAmount);
            long totalAmount = invoiceItems.Sum(x => x.FinalAmount);

            if (paymentMethod == "Cash" && request.CashReceived < totalAmount)
            {
                await tx.RollbackAsync();
                CleanupCopiedFile(copiedPrescriptionFullPath);
                return new CheckoutResultDto
                {
                    IsSuccess = false,
                    ErrorMessage = $"Tiền mặt khách đưa ({request.CashReceived:N0} ₫) nhỏ hơn tổng thanh toán ({totalAmount:N0} ₫)."
                };
            }

            var invoice = new Invoice
            {
                InvoiceCode = invoiceCode,
                ShiftId = openShift.Id,
                CashierId = request.CashierId,
                CreatedAt = now.ToString("yyyy-MM-ddTHH:mm:ss"),
                CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
                PaymentMethod = paymentMethod,
                CashReceived = paymentMethod == "Cash" ? request.CashReceived : totalAmount,
                DoctorName = string.IsNullOrWhiteSpace(request.DoctorName) ? null : request.DoctorName.Trim(),
                PrescriptionImagePath = storedPrescriptionRelPath,
                TotalPreTax = totalPreTax,
                TotalVat = totalVat,
                TotalAmount = totalAmount
            };

            invoice.Id = await _invoiceRepository.InsertInvoiceWithItemsAsync(conn, tx, invoice, invoiceItems);
            await _shiftRepository.AddSaleRevenueAsync(conn, tx, openShift.Id, paymentMethod, totalAmount);

            await tx.CommitAsync();

            long changeAmount = paymentMethod == "Cash" ? Math.Max(0, request.CashReceived - totalAmount) : 0;

            return new CheckoutResultDto
            {
                IsSuccess = true,
                CreatedInvoice = invoice,
                ReceiptLines = receiptLines,
                ChangeAmount = changeAmount
            };
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            CleanupCopiedFile(copiedPrescriptionFullPath);
            return new CheckoutResultDto
            {
                IsSuccess = false,
                ErrorMessage = $"Lỗi lưu giao dịch thanh toán: {ex.Message}"
            };
        }
    }

    private static void CleanupCopiedFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Bỏ qua lỗi dọn tệp tạm
        }
    }
}
