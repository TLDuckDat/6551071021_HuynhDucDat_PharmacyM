using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class InvoiceReturnLineViewModel : ObservableObject
{
    private readonly Action _onReturnChanged;

    public InvoiceReturnLineViewModel(Action onReturnChanged)
    {
        _onReturnChanged = onReturnChanged;
    }

    public int InvoiceItemId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public int QtyPurchased { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }

    [ObservableProperty]
    private int _returnQty;

    [ObservableProperty]
    private bool _restoreToStock = true;

    public string UnitPriceFormatted => $"{UnitPrice:N0} ₫";
    public string LineTotalFormatted => $"{LineTotal:N0} ₫";
    public long RefundLineAmount => Math.Clamp(ReturnQty, 0, QtyPurchased) * UnitPrice;
    public string RefundLineFormatted => $"{RefundLineAmount:N0} ₫";

    partial void OnReturnQtyChanged(int value)
    {
        if (value < 0) _returnQty = 0;
        else if (value > QtyPurchased) _returnQty = QtyPurchased;

        OnPropertyChanged(nameof(ReturnQty));
        OnPropertyChanged(nameof(RefundLineAmount));
        OnPropertyChanged(nameof(RefundLineFormatted));
        _onReturnChanged();
    }
}

public partial class InvoiceHistoryRowViewModel : ObservableObject
{
    public int Id { get; set; }
    public string InvoiceCode { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = "Tiền mặt";
    public long TotalAmount { get; set; }

    [ObservableProperty]
    private string _status = "Hoàn thành";

    public string TotalAmountFormatted => $"{TotalAmount:N0} ₫";

    public IBrush StatusBg => Status == "Hoàn thành"
        ? SolidColorBrush.Parse("#DCFCE7")
        : SolidColorBrush.Parse("#FEF3C7");

    public IBrush StatusFg => Status == "Hoàn thành"
        ? SolidColorBrush.Parse("#15803D")
        : SolidColorBrush.Parse("#B45309");

    public List<InvoiceReturnLineViewModel> Lines { get; } = new();

    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(StatusBg));
        OnPropertyChanged(nameof(StatusFg));
    }
}

public class TopSellingMedicineRowViewModel
{
    public int Rank { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public string SoldQtySummary { get; set; } = string.Empty;
    public long Revenue { get; set; }
    public long CostOfGoods { get; set; }
    public long GrossProfit => Revenue - CostOfGoods;
    public double MarginPercent => Revenue > 0 ? Math.Round(GrossProfit * 100.0 / Revenue, 1) : 0;

    public bool IsOtc => Category == "OTC";
    public bool IsEtc => Category == "ETC";
    public string RevenueFormatted => $"{Revenue:N0} ₫";
    public string CostFormatted => $"{CostOfGoods:N0} ₫";
    public string GrossProfitFormatted => $"{GrossProfit:N0} ₫";
    public string MarginFormatted => $"{MarginPercent:0.0}%";
}

public partial class ReportReturnViewModel : ViewModelBase
{
    // Tab 1: Lịch sử Hóa đơn & Đổi trả
    public ObservableCollection<InvoiceHistoryRowViewModel> Invoices { get; } = new();

    [ObservableProperty]
    private InvoiceHistoryRowViewModel? _selectedInvoice;

    public ObservableCollection<InvoiceReturnLineViewModel> SelectedInvoiceLines { get; } = new();

    [ObservableProperty]
    private string _returnReason = string.Empty;

    [ObservableProperty]
    private string _returnFeedbackMessage = "Chọn một hóa đơn phía trên và nhập SL trả ở bảng chi tiết bên dưới để thực hiện đổi trả.";

    public long EstimatedRefundAmount => SelectedInvoiceLines.Sum(x => x.RefundLineAmount);
    public string EstimatedRefundFormatted => $"{EstimatedRefundAmount:N0} ₫";

    // Tab 2: Thống kê Doanh thu & Lãi gộp
    [ObservableProperty]
    private DateTimeOffset? _fromDate = new DateTimeOffset(new DateTime(2026, 12, 1));

    [ObservableProperty]
    private DateTimeOffset? _toDate = new DateTimeOffset(new DateTime(2026, 12, 7));

    [ObservableProperty]
    private string _grossRevenueFormatted = "98.450.000 ₫";

    [ObservableProperty]
    private string _cogsFormatted = "71.280.000 ₫";

    [ObservableProperty]
    private string _refundTotalFormatted = "1.420.000 ₫";

    [ObservableProperty]
    private string _grossProfitFormatted = "25.750.000 ₫";

    [ObservableProperty]
    private string _reportStatusMessage = "Kỳ báo cáo: 01/12/2026 – 07/12/2026 • Giá vốn tính theo chụp lô thực xuất (UnitCostBase100).";

    public ObservableCollection<TopSellingMedicineRowViewModel> TopSellingMedicines { get; } = new();

    public event Action? RequestExportCsvFile;

    public ReportReturnViewModel()
    {
        SeedMockHistoryAndReports();
        SelectedInvoice = Invoices.FirstOrDefault();
    }

    partial void OnSelectedInvoiceChanged(InvoiceHistoryRowViewModel? value)
    {
        SelectedInvoiceLines.Clear();
        if (value is not null)
        {
            foreach (var line in value.Lines)
            {
                SelectedInvoiceLines.Add(line);
            }
        }
        NotifyRefundTotal();
    }

    private void NotifyRefundTotal()
    {
        OnPropertyChanged(nameof(EstimatedRefundAmount));
        OnPropertyChanged(nameof(EstimatedRefundFormatted));
    }

    [RelayCommand]
    private void ConfirmReturn()
    {
        if (SelectedInvoice is null) return;

        var returningLines = SelectedInvoiceLines.Where(x => x.ReturnQty > 0).ToList();
        if (returningLines.Count == 0)
        {
            ReturnFeedbackMessage = "Vui lòng nhập SL trả > 0 cho ít nhất một mặt hàng cần hoàn trả.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ReturnReason))
        {
            ReturnFeedbackMessage = "Bắt buộc nhập Lý do trả hàng (VD: Dị ứng thuốc, Bác sĩ đổi phác đồ...).";
            return;
        }

        long refund = EstimatedRefundAmount;
        int restoredCount = returningLines.Count(x => x.RestoreToStock);
        SelectedInvoice.Status = "Đã trả một phần";
        ReturnFeedbackMessage = $"Đã xác nhận phiếu đổi trả HĐ {SelectedInvoice.InvoiceCode}: Hoàn {refund:N0} ₫ ({restoredCount}/{returningLines.Count} dòng hoàn kho đúng lô gốc).";

        foreach (var l in returningLines) l.ReturnQty = 0;
        ReturnReason = string.Empty;
        NotifyRefundTotal();
    }

    [RelayCommand]
    private void FilterReport()
    {
        string fromStr = FromDate?.ToString("dd/MM/yyyy") ?? "01/12/2026";
        string toStr = ToDate?.ToString("dd/MM/yyyy") ?? "07/12/2026";
        ReportStatusMessage = $"Đã lọc dữ liệu doanh thu & lãi gộp từ ngày {fromStr} đến {toStr}.";
    }

    [RelayCommand]
    private void ExportCsv()
    {
        if (RequestExportCsvFile != null)
        {
            RequestExportCsvFile.Invoke();
        }
        else
        {
            ReportStatusMessage = $"[Mock] Đã xuất báo cáo lãi gộp ra tệp BaoCao_LaiGop_{DateTime.Now:yyyyMMdd}.csv";
        }
    }

    private void SeedMockHistoryAndReports()
    {
        var inv1 = new InvoiceHistoryRowViewModel
        {
            Id = 1,
            InvoiceCode = "HD-20261207-0048",
            CreatedAt = "07/12/2026 10:15",
            CustomerName = "BN: Trần Quốc Tuấn (BS. Hùng)",
            PaymentMethod = "Tiền mặt",
            TotalAmount = 385_000,
            Status = "Hoàn thành"
        };
        inv1.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 101,
            MedicineName = "Augmentin 1g (GSK)",
            BatchNumber = "B2501A",
            UnitName = "Hộp",
            QtyPurchased = 1,
            UnitPrice = 245_000,
            LineTotal = 245_000,
            ReturnQty = 0,
            RestoreToStock = true
        });
        inv1.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 102,
            MedicineName = "Panadol Extra Đỏ",
            BatchNumber = "P2411A",
            UnitName = "Vỉ",
            QtyPurchased = 2,
            UnitPrice = 22_000,
            LineTotal = 44_000,
            ReturnQty = 1,
            RestoreToStock = true
        });
        inv1.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 103,
            MedicineName = "Berocca Performance Cam",
            BatchNumber = "BER2505",
            UnitName = "Tuýp",
            QtyPurchased = 1,
            UnitPrice = 96_000,
            LineTotal = 96_000,
            ReturnQty = 0,
            RestoreToStock = true
        });

        var inv2 = new InvoiceHistoryRowViewModel
        {
            Id = 2,
            InvoiceCode = "HD-20261207-0047",
            CreatedAt = "07/12/2026 09:42",
            CustomerName = "Khách mua lẻ",
            PaymentMethod = "Chuyển khoản VietQR",
            TotalAmount = 154_000,
            Status = "Hoàn thành"
        };
        inv2.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 201,
            MedicineName = "Panadol Extra Đỏ",
            BatchNumber = "P2411A",
            UnitName = "Vỉ",
            QtyPurchased = 4,
            UnitPrice = 22_000,
            LineTotal = 88_000,
            ReturnQty = 0,
            RestoreToStock = true
        });
        inv2.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 202,
            MedicineName = "Nước súc miệng Listerine 250ml",
            BatchNumber = "LS2502",
            UnitName = "Chai",
            QtyPurchased = 1,
            UnitPrice = 66_000,
            LineTotal = 66_000,
            ReturnQty = 0,
            RestoreToStock = false
        });

        var inv3 = new InvoiceHistoryRowViewModel
        {
            Id = 3,
            InvoiceCode = "HD-20261206-0119",
            CreatedAt = "06/12/2026 19:20",
            CustomerName = "BN: Nguyễn Thị Mai",
            PaymentMethod = "Tiền mặt",
            TotalAmount = 330_000,
            Status = "Đã trả một phần"
        };
        inv3.Lines.Add(new InvoiceReturnLineViewModel(NotifyRefundTotal)
        {
            InvoiceItemId = 301,
            MedicineName = "Warfarin 5mg DHG",
            BatchNumber = "WF2504",
            UnitName = "Hộp",
            QtyPurchased = 1,
            UnitPrice = 330_000,
            LineTotal = 330_000,
            ReturnQty = 0,
            RestoreToStock = true
        });

        Invoices.Add(inv1);
        Invoices.Add(inv2);
        Invoices.Add(inv3);

        TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
        {
            Rank = 1,
            MedicineCode = "MED-002",
            MedicineName = "Augmentin 1g (GSK)",
            Category = "ETC",
            SoldQtySummary = "98 Hộp (1.372 Viên)",
            Revenue = 24_010_000,
            CostOfGoods = 19_482_400
        });
        TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
        {
            Rank = 2,
            MedicineCode = "MED-001",
            MedicineName = "Panadol Extra Đỏ",
            Category = "OTC",
            SoldQtySummary = "42 Hộp, 15 Vỉ (7.740 Viên)",
            Revenue = 14_280_000,
            CostOfGoods = 10_990_800
        });
        TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
        {
            Rank = 3,
            MedicineCode = "MED-004",
            MedicineName = "Berocca Performance Hương Cam",
            Category = "OTC",
            SoldQtySummary = "115 Tuýp (1.150 Viên)",
            Revenue = 11_040_000,
            CostOfGoods = 8_740_000
        });
        TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
        {
            Rank = 4,
            MedicineCode = "MED-019",
            MedicineName = "Nexium Mups 40mg (AstraZeneca)",
            Category = "ETC",
            SoldQtySummary = "34 Hộp (476 Viên)",
            Revenue = 18_700_000,
            CostOfGoods = 14_756_000
        });
        TopSellingMedicines.Add(new TopSellingMedicineRowViewModel
        {
            Rank = 5,
            MedicineCode = "MED-010",
            MedicineName = "Nước súc miệng Listerine Cool Mint 250ml",
            Category = "OTC",
            SoldQtySummary = "86 Chai",
            Revenue = 5_676_000,
            CostOfGoods = 3_956_000
        });
    }
}
