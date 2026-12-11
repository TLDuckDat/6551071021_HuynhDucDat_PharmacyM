using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class ReportReturnViewModel : ViewModelBase
{
    private readonly InvoiceRepository? _invoiceRepository;
    private readonly MedicineRepository? _medicineRepository;
    private readonly SalesReturnService? _salesReturnService;
    private readonly CsvExportService? _csvExportService;
    private readonly StockDisplayFormatter? _stockFormatter;
    private readonly TaxRoundingService? _taxRoundingService;
    private readonly UserSession? _userSession;

    private FinancialReportDto _lastFinancialReport = new();

    // Phân quyền xem tab Báo cáo lãi gộp (chỉ Admin)
    [ObservableProperty]
    private bool _canViewProfitReport = true;

    // Tab 1: Lịch sử Hóa đơn & Đổi trả
    [ObservableProperty]
    private string _invoiceSearchKeyword = string.Empty;

    public ObservableCollection<string> RefundMethodOptions { get; } = new() { "Tiền mặt", "Chuyển khoản" };

    [ObservableProperty]
    private string _selectedRefundMethod = "Tiền mặt";

    public ObservableCollection<InvoiceHistoryRowViewModel> Invoices { get; } = new();

    [ObservableProperty]
    private InvoiceHistoryRowViewModel? _selectedInvoice;

    public ObservableCollection<InvoiceReturnLineViewModel> SelectedInvoiceLines { get; } = new();

    [ObservableProperty]
    private string _returnReason = string.Empty;

    [ObservableProperty]
    private string _adminApprovalPassword = string.Empty;

    [ObservableProperty]
    private string _returnFeedbackMessage = "Chọn một hóa đơn phía trên và nhập SL cơ sở cần trả ở bảng bên dưới để lập phiếu đổi trả.";

    [ObservableProperty]
    private bool _isBusy;

    public bool IsSelectedInvoiceOver48Hours => SelectedInvoice?.IsOver48Hours == true;
    public bool NeedsAdminApprovalPassword => IsSelectedInvoiceOver48Hours && !(_userSession?.IsAdmin ?? false);
    public bool HasSelectedInvoice => SelectedInvoice is not null;

    public long EstimatedRefundAmount => SelectedInvoiceLines.Sum(x => x.RefundLineAmount);
    public string EstimatedRefundFormatted => $"{EstimatedRefundAmount:N0} ₫";

    // Tab 2: Thống kê Doanh thu & Lãi gộp
    [ObservableProperty]
    private DateTimeOffset? _fromDate = new DateTimeOffset(DateTime.Today.AddDays(-7));

    [ObservableProperty]
    private DateTimeOffset? _toDate = new DateTimeOffset(DateTime.Today);

    [ObservableProperty]
    private string _grossRevenueFormatted = "0 ₫";

    [ObservableProperty]
    private string _cogsFormatted = "0 ₫";

    [ObservableProperty]
    private string _refundTotalFormatted = "0 ₫";

    [ObservableProperty]
    private string _grossProfitFormatted = "0 ₫";

    [ObservableProperty]
    private string _channelBreakdownSummary = "Tiền mặt: 0 ₫ (0%) • VietQR: 0 ₫ (0%)   |   OTC: 0 ₫ (0%) • ETC: 0 ₫ (0%)";

    [ObservableProperty]
    private string _reportStatusMessage = "Chọn khoảng ngày và nhấn Lọc dữ liệu để xem báo cáo tài chính.";

    public ObservableCollection<TopSellingMedicineRowViewModel> TopSellingMedicines { get; } = new();

    public event Action? RequestExportCsvFile;
    public event Action<ReceiptPreviewViewModel>? RequestOpenReceiptPreview;

    public ReportReturnViewModel()
    {
    }

    public ReportReturnViewModel(
        InvoiceRepository invoiceRepository,
        MedicineRepository medicineRepository,
        SalesReturnService salesReturnService,
        CsvExportService csvExportService,
        StockDisplayFormatter stockFormatter,
        TaxRoundingService taxRoundingService,
        UserSession userSession)
    {
        _invoiceRepository = invoiceRepository;
        _medicineRepository = medicineRepository;
        _salesReturnService = salesReturnService;
        _csvExportService = csvExportService;
        _stockFormatter = stockFormatter;
        _taxRoundingService = taxRoundingService;
        _userSession = userSession;
    }

    public override async Task LoadAsync()
    {
        CanViewProfitReport = _userSession?.IsAdmin ?? true;
        await SearchInvoicesAsync();
        if (CanViewProfitReport)
        {
            await FilterReportAsync();
        }
    }

    partial void OnSelectedInvoiceChanged(InvoiceHistoryRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedInvoice));
        OnPropertyChanged(nameof(IsSelectedInvoiceOver48Hours));
        OnPropertyChanged(nameof(NeedsAdminApprovalPassword));
        AdminApprovalPassword = string.Empty;
        _ = LoadSelectedInvoiceLinesAsync(value);
    }

    [RelayCommand]
    private async Task SearchInvoicesAsync()
    {
        if (_invoiceRepository is null || _salesReturnService is null) return;

        try
        {
            var previousId = SelectedInvoice?.Id;
            var rows = (await _invoiceRepository.GetInvoiceHistoryWithReturnStatusAsync(
                keyword: InvoiceSearchKeyword)).ToList();

            Invoices.Clear();
            foreach (var inv in rows)
            {
                string status;
                if (inv.TotalBaseQtyReturned <= 0)
                    status = "Hoàn thành";
                else if (inv.TotalBaseQtyReturned >= inv.TotalBaseQtySold)
                    status = "Đã hoàn toàn bộ";
                else
                    status = "Đã trả một phần";

                Invoices.Add(new InvoiceHistoryRowViewModel
                {
                    Id = inv.Id,
                    InvoiceCode = inv.InvoiceCode,
                    CreatedAtIso = inv.CreatedAt,
                    CreatedAt = inv.CreatedAt.Replace('T', ' '),
                    CashierName = inv.CashierName,
                    CustomerName = string.IsNullOrWhiteSpace(inv.CustomerName) ? "Khách mua lẻ" : inv.CustomerName,
                    DoctorName = inv.DoctorName ?? string.Empty,
                    RawPaymentMethod = inv.PaymentMethod,
                    PaymentMethod = inv.PaymentMethod == "Transfer" ? "Chuyển khoản VietQR" : "Tiền mặt",
                    CashReceived = inv.CashReceived,
                    TotalPreTax = inv.TotalPreTax,
                    TotalVat = inv.TotalVat,
                    TotalAmount = inv.TotalAmount,
                    TotalRefundedAmount = inv.TotalRefundedAmount,
                    IsOver48Hours = _salesReturnService.IsOver48Hours(inv.CreatedAt),
                    Status = status
                });
            }

            SelectedInvoice = Invoices.FirstOrDefault(x => x.Id == previousId) ?? Invoices.FirstOrDefault();
            if (Invoices.Count == 0)
            {
                SelectedInvoiceLines.Clear();
                NotifyRefundTotal();
                ReturnFeedbackMessage = "Chưa có hóa đơn bán lẻ nào phù hợp điều kiện tìm kiếm.";
            }
        }
        catch (Exception ex)
        {
            ReturnFeedbackMessage = $"⚠ Lỗi tải danh sách hóa đơn: {ex.Message}";
        }
    }

    private async Task LoadSelectedInvoiceLinesAsync(InvoiceHistoryRowViewModel? invoice)
    {
        SelectedInvoiceLines.Clear();
        if (invoice is null || _invoiceRepository is null)
        {
            NotifyRefundTotal();
            return;
        }

        try
        {
            var lines = (await _invoiceRepository.GetDetailedInvoiceLinesAsync(invoice.Id)).ToList();
            foreach (var l in lines)
            {
                long unitPrice = l.QtySold > 0 ? l.FinalAmount / l.QtySold : 0;
                SelectedInvoiceLines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal, _taxRoundingService)
                {
                    InvoiceItemId = l.InvoiceItemId,
                    BatchId = l.BatchId,
                    MedicineName = l.MedicineName,
                    BatchNumber = l.BatchNumber,
                    ExpiryDate = l.ExpiryDate,
                    UnitName = l.UnitName,
                    BaseUnitName = l.BaseUnitName,
                    QtyPurchased = l.QtySold,
                    QtyBaseUnit = l.QtyBaseUnit,
                    QtyBaseAlreadyReturned = l.QtyBaseAlreadyReturned,
                    VatRate = l.VatRate,
                    PreTaxAmount = l.PreTaxAmount,
                    VatAmount = l.VatAmount,
                    UnitPrice = unitPrice,
                    LineTotal = l.FinalAmount
                });
            }

            NotifyRefundTotal();
        }
        catch (Exception ex)
        {
            ReturnFeedbackMessage = $"⚠ Lỗi tải chi tiết hóa đơn: {ex.Message}";
        }
    }

    private void NotifyRefundTotal()
    {
        OnPropertyChanged(nameof(EstimatedRefundAmount));
        OnPropertyChanged(nameof(EstimatedRefundFormatted));
    }

    [RelayCommand]
    private void ViewSelectedInvoiceReceipt()
    {
        if (SelectedInvoice is null) return;

        var inv = SelectedInvoice;
        var vm = new ReceiptPreviewViewModel
        {
            PharmacyName = "NHÀ THUỐC CHUẨN GPP PHARMACYM",
            PharmacyAddress = "Bản sao hóa đơn bán lẻ (In lại từ lịch sử)",
            InvoiceCode = inv.InvoiceCode,
            CreatedAt = inv.CreatedAt,
            CashierName = inv.CashierName,
            CustomerName = inv.CustomerName,
            DoctorInfo = inv.DoctorName,
            PaymentMethod = inv.PaymentMethod,
            TotalPreTax = inv.TotalPreTax,
            TotalVat = inv.TotalVat,
            GrandTotal = inv.TotalAmount,
            CashReceived = inv.CashReceived,
            ChangeAmount = inv.RawPaymentMethod == "Cash" ? Math.Max(0, inv.CashReceived - inv.TotalAmount) : 0
        };

        foreach (var l in SelectedInvoiceLines)
        {
            vm.Items.Add(new ReceiptLineItem
            {
                MedicineName = l.MedicineName,
                UnitName = l.UnitName,
                Quantity = l.QtyPurchased,
                BatchInfo = $"Lô {l.BatchNumber} (HSD {l.ExpiryDate})",
                VatRate = l.VatRate,
                UnitPrice = l.UnitPrice,
                LineTotal = l.LineTotal
            });
        }

        foreach (var rate in new[] { 0, 5, 8, 10 })
        {
            var group = SelectedInvoiceLines.Where(x => x.VatRate == rate).ToList();
            if (group.Count == 0) continue;
            vm.VatSummaryRows.Add(new ReceiptVatSummaryRow
            {
                VatGroupLabel = $"Thuế GTGT {rate}%",
                PreTaxAmount = group.Sum(x => x.PreTaxAmount),
                VatAmount = group.Sum(x => x.VatAmount),
                SubTotal = group.Sum(x => x.LineTotal)
            });
        }

        RequestOpenReceiptPreview?.Invoke(vm);
    }

    [RelayCommand]
    private async Task ConfirmReturnAsync()
    {
        if (IsBusy || SelectedInvoice is null || _salesReturnService is null || _userSession?.CurrentUser is null)
            return;

        var returningLines = SelectedInvoiceLines.Where(x => x.ReturnQty > 0).ToList();
        if (returningLines.Count == 0)
        {
            ReturnFeedbackMessage = "⚠ Vui lòng nhập SL cơ sở trả > 0 cho ít nhất một dòng hàng.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ReturnReason))
        {
            ReturnFeedbackMessage = "⚠ Bắt buộc nhập Lý do đổi trả hàng.";
            return;
        }

        IsBusy = true;
        try
        {
            var request = new SalesReturnRequestDto
            {
                OriginalInvoiceId = SelectedInvoice.Id,
                RequestedByUserId = _userSession.CurrentUser.Id,
                IsRequesterAdmin = _userSession.IsAdmin,
                AdminApprovalPassword = AdminApprovalPassword,
                Reason = ReturnReason.Trim(),
                RefundMethod = SelectedRefundMethod == "Chuyển khoản" ? "Transfer" : "Cash",
                Lines = returningLines.Select(l => new SalesReturnLineInputDto
                {
                    OriginalInvoiceItemId = l.InvoiceItemId,
                    BatchId = l.BatchId,
                    QtyBaseToReturn = l.ReturnQty,
                    RestoreToStock = l.RestoreToStock
                }).ToList()
            };

            var result = await _salesReturnService.ProcessReturnAsync(request);
            if (!result.IsSuccess)
            {
                ReturnFeedbackMessage = $"⚠ {result.ErrorMessage}";
                return;
            }

            var invoiceCode = SelectedInvoice.InvoiceCode;
            ReturnReason = string.Empty;
            AdminApprovalPassword = string.Empty;

            await SearchInvoicesAsync();
            if (CanViewProfitReport)
            {
                await FilterReportAsync();
            }

            ReturnFeedbackMessage = $"✓ Đã lập phiếu đổi trả #{result.CreatedReturnId} cho HĐ {invoiceCode}: Hoàn {result.TotalRefundAmount:N0} ₫ ({result.RestoredLineCount}/{returningLines.Count} dòng hoàn tồn đúng lô gốc).";
        }
        catch (Exception ex)
        {
            ReturnFeedbackMessage = $"⚠ Lỗi xác nhận đổi trả: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task FilterReportAsync()
    {
        if (!CanViewProfitReport || _invoiceRepository is null || _medicineRepository is null || _stockFormatter is null)
            return;

        try
        {
            var from = (FromDate?.Date ?? DateTime.Today.AddDays(-7));
            var to = (ToDate?.Date ?? DateTime.Today);
            if (from > to)
            {
                ReportStatusMessage = "⚠ Ngày bắt đầu phải nhỏ hơn hoặc bằng ngày kết thúc.";
                return;
            }

            var fromIso = from.ToString("yyyy-MM-ddT00:00:00");
            var toIso = to.ToString("yyyy-MM-ddT23:59:59");

            var report = await _invoiceRepository.GetFinancialSummaryAsync(fromIso, toIso);
            _lastFinancialReport = report;

            GrossRevenueFormatted = $"{report.GrossRevenue:N0} ₫";
            CogsFormatted = $"{report.CostOfGoodsSold:N0} ₫";
            RefundTotalFormatted = $"{report.RefundTotal:N0} ₫";
            GrossProfitFormatted = $"{report.GrossProfit:N0} ₫";

            // Tỷ trọng doanh thu theo kênh thanh toán & phân loại OTC/ETC (FR-05.02)
            double cashPct = report.GrossRevenue > 0 ? Math.Round(report.CashRevenue * 100.0 / report.GrossRevenue, 1) : 0;
            double transferPct = report.GrossRevenue > 0 ? Math.Round(report.TransferRevenue * 100.0 / report.GrossRevenue, 1) : 0;
            long catTotal = report.OtcRevenue + report.EtcRevenue;
            double otcPct = catTotal > 0 ? Math.Round(report.OtcRevenue * 100.0 / catTotal, 1) : 0;
            double etcPct = catTotal > 0 ? Math.Round(report.EtcRevenue * 100.0 / catTotal, 1) : 0;

            ChannelBreakdownSummary =
                $"Tiền mặt: {report.CashRevenue:N0} ₫ ({cashPct:0.0}%) • VietQR: {report.TransferRevenue:N0} ₫ ({transferPct:0.0}%)   |   OTC: {report.OtcRevenue:N0} ₫ ({otcPct:0.0}%) • ETC: {report.EtcRevenue:N0} ₫ ({etcPct:0.0}%)";

            var unitsByMed = (await _medicineRepository.GetAllUnitsAsync())
                .GroupBy(u => u.MedicineId)
                .ToDictionary(g => g.Key, g => g.ToList());

            TopSellingMedicines.Clear();
            int rank = 1;
            foreach (var item in report.TopMedicines)
            {
                unitsByMed.TryGetValue(item.MedicineId, out var medUnits);
                TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
                {
                    Rank = rank++,
                    MedicineCode = item.MedicineCode,
                    MedicineName = item.MedicineName,
                    Category = item.Category,
                    SoldQtySummary = _stockFormatter.Format(item.TotalBaseSold, item.BaseUnitName, medUnits),
                    Revenue = item.NetRevenue,
                    CostOfGoods = item.CostOfGoodsSold
                });
            }

            ReportStatusMessage = $"Đã tổng hợp {report.InvoiceCount:N0} hóa đơn ({from:dd/MM/yyyy} – {to:dd/MM/yyyy}) • Doanh thu thuần: {report.NetRevenue:N0} ₫.";
        }
        catch (Exception ex)
        {
            ReportStatusMessage = $"⚠ Lỗi lọc báo cáo tài chính: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ExportCsv()
    {
        if (!CanViewProfitReport) return;
        RequestExportCsvFile?.Invoke();
    }

    public async Task ExecuteExportCsvAsync(string destinationPath)
    {
        if (_invoiceRepository is null || _csvExportService is null) return;

        try
        {
            var from = FromDate?.Date ?? DateTime.Today.AddDays(-7);
            var to = ToDate?.Date ?? DateTime.Today;
            var fromIso = from.ToString("yyyy-MM-ddT00:00:00");
            var toIso = to.ToString("yyyy-MM-ddT23:59:59");

            var summary = await _invoiceRepository.GetFinancialSummaryAsync(fromIso, toIso);
            var rows = await _invoiceRepository.GetInvoiceExportRowsAsync(fromIso, toIso);

            await _csvExportService.ExportFinancialReportAsync(destinationPath, from, to, summary, rows);
            ReportStatusMessage = $"✓ Đã xuất báo cáo CSV (UTF-8 BOM) tới: {System.IO.Path.GetFileName(destinationPath)}";
        }
        catch (Exception ex)
        {
            ReportStatusMessage = $"⚠ Lỗi xuất tệp CSV: {ex.Message}";
        }
    }
}
