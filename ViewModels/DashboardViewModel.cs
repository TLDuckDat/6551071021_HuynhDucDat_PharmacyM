using System;
using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class ExpiryAlertItemViewModel : ObservableObject
{
    private readonly Action<ExpiryAlertItemViewModel>? _onQuarantine;

    public ExpiryAlertItemViewModel(Action<ExpiryAlertItemViewModel>? onQuarantine = null)
    {
        _onQuarantine = onQuarantine;
    }

    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public int DaysRemaining { get; set; }
    public string StockDisplay { get; set; } = string.Empty;

    [ObservableProperty]
    private bool _isQuarantined;

    public string DaysRemainingDisplay => DaysRemaining < 0
        ? $"Quá hạn {Math.Abs(DaysRemaining)} ngày"
        : $"Còn {DaysRemaining} ngày";

    public string AlertLevelText
    {
        get
        {
            if (IsQuarantined) return "Đã biệt trữ";
            if (DaysRemaining < 0) return "ĐỎ • Hết hạn";
            if (DaysRemaining < 30) return "ĐỎ • < 30 ngày";
            if (DaysRemaining < 90) return "CAM • 30-89 ngày";
            return "VÀNG • 90-179 ngày";
        }
    }

    public IBrush AlertBadgeBackground
    {
        get
        {
            if (IsQuarantined) return SolidColorBrush.Parse("#E2E8F0");
            if (DaysRemaining < 30) return SolidColorBrush.Parse("#FEE2E2");
            if (DaysRemaining < 90) return SolidColorBrush.Parse("#FFEDD5");
            return SolidColorBrush.Parse("#FEF9C3");
        }
    }

    public IBrush AlertBadgeForeground
    {
        get
        {
            if (IsQuarantined) return SolidColorBrush.Parse("#475569");
            if (DaysRemaining < 30) return SolidColorBrush.Parse("#DC2626");
            if (DaysRemaining < 90) return SolidColorBrush.Parse("#D97706");
            return SolidColorBrush.Parse("#A16207");
        }
    }

    public bool CanQuarantine => !IsQuarantined;
    public string QuarantineButtonText => IsQuarantined ? "Đã khóa" : "Biệt trữ";

    partial void OnIsQuarantinedChanged(bool value)
    {
        OnPropertyChanged(nameof(AlertLevelText));
        OnPropertyChanged(nameof(AlertBadgeBackground));
        OnPropertyChanged(nameof(AlertBadgeForeground));
        OnPropertyChanged(nameof(CanQuarantine));
        OnPropertyChanged(nameof(QuarantineButtonText));
    }

    [RelayCommand]
    private void Quarantine()
    {
        if (IsQuarantined) return;
        IsQuarantined = true;
        _onQuarantine?.Invoke(this);
    }
}

public class LowStockItemViewModel
{
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int CurrentBaseQty { get; set; }
    public int MinStockBase { get; set; }
    public string BaseUnitName { get; set; } = "Viên";

    public string CurrentStockText => $"{CurrentBaseQty} {BaseUnitName}";
    public string MinStockText => $"{MinStockBase} {BaseUnitName}";
    public string DeficitText => $"Thiếu {Math.Max(0, MinStockBase - CurrentBaseQty)} {BaseUnitName}";
}

public partial class DashboardViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _todayRevenue = "14.850.000 ₫";

    [ObservableProperty]
    private string _todayRevenueHint = "▲ +12,4% so với ca hôm qua";

    [ObservableProperty]
    private string _todayInvoiceCount = "48 hóa đơn";

    [ObservableProperty]
    private string _todayInvoiceHint = "32 Tiền mặt • 16 VietQR";

    [ObservableProperty]
    private string _expiringBatchCount = "6 lô cảnh báo";

    [ObservableProperty]
    private string _expiringBatchHint = "2 Đỏ (<30d) • 2 Cam • 2 Vàng";

    [ObservableProperty]
    private string _lowStockCount = "5 mặt hàng";

    [ObservableProperty]
    private string _lowStockHint = "Dưới ngưỡng an toàn tối thiểu";

    [ObservableProperty]
    private string _quickActionFeedback = "Hệ thống SQLite WAL sẵn sàng • Lần sao lưu gần nhất: 07/12/2026 07:30";

    public ObservableCollection<ExpiryAlertItemViewModel> ExpiryAlerts { get; } = new();
    public ObservableCollection<LowStockItemViewModel> LowStockItems { get; } = new();

    public event Action? RequestOpenShiftDialog;
    public event Action? RequestBackupDatabaseFile;
    public event Action? RequestRestoreDatabaseFile;

    public DashboardViewModel()
    {
        LoadMockData();
    }

    private void LoadMockData()
    {
        ExpiryAlerts.Clear();
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 101,
            BatchNumber = "LOT-AMX2401",
            MedicineName = "Amoxicillin 500mg Mekophar",
            ExpiryDate = "2026-12-02",
            DaysRemaining = -5,
            StockDisplay = "1 Hộp, 2 Vỉ (120 Viên)"
        });
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 102,
            BatchNumber = "LOT-EFF2412",
            MedicineName = "Efferalgan 500mg Sủi (UPSA)",
            ExpiryDate = "2026-12-25",
            DaysRemaining = 18,
            StockDisplay = "3 Hộp, 1 Vỉ (52 Viên)"
        });
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 103,
            BatchNumber = "LOT-AUG2501",
            MedicineName = "Augmentin 1g (GSK)",
            ExpiryDate = "2027-01-28",
            DaysRemaining = 52,
            StockDisplay = "2 Hộp (28 Viên)"
        });
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 104,
            BatchNumber = "LOT-SME2502",
            MedicineName = "Smecta 3g Trị tiêu chảy",
            ExpiryDate = "2027-02-19",
            DaysRemaining = 74,
            StockDisplay = "1 Hộp, 12 Gói (42 Gói)"
        });
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 105,
            BatchNumber = "LOT-PAN2504",
            MedicineName = "Panadol Extra Đỏ",
            ExpiryDate = "2027-04-15",
            DaysRemaining = 129,
            StockDisplay = "4 Hộp, 5 Vỉ (780 Viên)"
        });
        ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
        {
            BatchId = 106,
            BatchNumber = "LOT-BER2505",
            MedicineName = "Berocca Performance Cam",
            ExpiryDate = "2027-05-20",
            DaysRemaining = 164,
            StockDisplay = "6 Tuýp (60 Viên)"
        });

        LowStockItems.Clear();
        LowStockItems.Add(new LowStockItemViewModel
        {
            MedicineCode = "MED-004",
            MedicineName = "Oresol 245 DHG (Cam)",
            Category = "OTC",
            CurrentBaseQty = 18,
            MinStockBase = 100,
            BaseUnitName = "Gói"
        });
        LowStockItems.Add(new LowStockItemViewModel
        {
            MedicineCode = "MED-009",
            MedicineName = "Concor 5mg (Bisoprolol)",
            Category = "ETC",
            CurrentBaseQty = 20,
            MinStockBase = 90,
            BaseUnitName = "Viên"
        });
        LowStockItems.Add(new LowStockItemViewModel
        {
            MedicineCode = "MED-012",
            MedicineName = "Ventolin Inhaler 100mcg",
            Category = "ETC",
            CurrentBaseQty = 2,
            MinStockBase = 10,
            BaseUnitName = "Bình"
        });
        LowStockItems.Add(new LowStockItemViewModel
        {
            MedicineCode = "MED-015",
            MedicineName = "Nước muối sinh lý Natri Clorid 0.9% 500ml",
            Category = "OTC",
            CurrentBaseQty = 9,
            MinStockBase = 40,
            BaseUnitName = "Chai"
        });
        LowStockItems.Add(new LowStockItemViewModel
        {
            MedicineCode = "MED-019",
            MedicineName = "Nexium Mups 40mg (AstraZeneca)",
            Category = "ETC",
            CurrentBaseQty = 14,
            MinStockBase = 56,
            BaseUnitName = "Viên"
        });
    }

    private void OnBatchQuarantined(ExpiryAlertItemViewModel item)
    {
        QuickActionFeedback = $"Đã chuyển lô {item.BatchNumber} ({item.MedicineName}) sang trạng thái BIỆT TRỮ — khóa xuất bán FEFO.";
    }

    [RelayCommand]
    private void OpenShiftAction()
    {
        if (RequestOpenShiftDialog != null)
        {
            RequestOpenShiftDialog.Invoke();
        }
        else
        {
            QuickActionFeedback = "Đã mở hộp thoại Mở / Chốt ca làm việc.";
        }
    }

    [RelayCommand]
    private void BackupDatabase()
    {
        if (RequestBackupDatabaseFile != null)
        {
            RequestBackupDatabaseFile.Invoke();
        }
        else
        {
            QuickActionFeedback = $"[Mock] Đã sao lưu an toàn CSDL ra tệp pharmacy_backup_{DateTime.Now:yyyyMMdd_HHmm}.db";
        }
    }

    [RelayCommand]
    private void RestoreDatabase()
    {
        if (RequestRestoreDatabaseFile != null)
        {
            RequestRestoreDatabaseFile.Invoke();
        }
        else
        {
            QuickActionFeedback = "[Mock] Chức năng khôi phục CSDL (.db) sẵn sàng nhận tệp sao lưu.";
        }
    }
}
