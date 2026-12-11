using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly MedicineRepository? _medicineRepository;
    private readonly InvoiceRepository? _invoiceRepository;
    private readonly StockDisplayFormatter? _stockFormatter;
    private readonly BackupService? _backupService;
    private readonly UserSession? _userSession;

    [ObservableProperty]
    private string _todayRevenue = "0 ₫";

    [ObservableProperty]
    private string _todayRevenueHint = "Chưa có dữ liệu doanh thu hôm nay";

    [ObservableProperty]
    private string _todayInvoiceCount = "0 hóa đơn";

    [ObservableProperty]
    private string _todayInvoiceHint = "0 Tiền mặt • 0 VietQR";

    [ObservableProperty]
    private string _expiringBatchCount = "0 lô cảnh báo";

    [ObservableProperty]
    private string _expiringBatchHint = "Chưa có lô cận / hết hạn (< 180 ngày)";

    [ObservableProperty]
    private string _lowStockCount = "0 mặt hàng";

    [ObservableProperty]
    private string _lowStockHint = "Dưới ngưỡng an toàn tối thiểu";

    [ObservableProperty]
    private string _quickActionFeedback = "Hệ thống SQLite WAL sẵn sàng.";

    public bool IsAdmin => _userSession?.IsAdmin ?? true;

    public ObservableCollection<ExpiryAlertItemViewModel> ExpiryAlerts { get; } = new();
    public ObservableCollection<LowStockItemViewModel> LowStockItems { get; } = new();

    public event Action? RequestOpenShiftDialog;
    public event Action? RequestBackupDatabaseFile;
    public event Action? RequestRestoreDatabaseFile;
    public event Action? DatabaseRestored;

    public DashboardViewModel()
    {
    }

    public DashboardViewModel(
        MedicineRepository medicineRepository,
        InvoiceRepository invoiceRepository,
        StockDisplayFormatter stockFormatter,
        BackupService backupService,
        UserSession userSession)
    {
        _medicineRepository = medicineRepository;
        _invoiceRepository = invoiceRepository;
        _stockFormatter = stockFormatter;
        _backupService = backupService;
        _userSession = userSession;
    }

    /// <summary>Tải toàn bộ KPI trong ngày, cảnh báo hạn dùng 3 mức màu và thuốc tồn kho thấp từ SQLite</summary>
    public override async Task LoadAsync()
    {
        if (_medicineRepository is null || _invoiceRepository is null || _stockFormatter is null)
            return;

        try
        {
            var today = DateTime.Today;
            var kpi = await _invoiceRepository.GetTodayKpiAsync(today);

            TodayRevenue = $"{kpi.NetRevenue:N0} ₫";
            TodayRevenueHint = kpi.RefundTotal > 0
                ? $"Gộp {kpi.GrossRevenue:N0} ₫ • Hoàn trả {kpi.RefundTotal:N0} ₫"
                : "Doanh thu thuần trong ngày (đã gồm VAT)";

            TodayInvoiceCount = $"{kpi.InvoiceCount:N0} hóa đơn";
            TodayInvoiceHint = $"{kpi.CashInvoiceCount} Tiền mặt • {kpi.TransferInvoiceCount} VietQR";

            var unitsByMedicine = (await _medicineRepository.GetAllUnitsAsync())
                .GroupBy(u => u.MedicineId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // FR-01.02: Lô hết hạn hoặc còn hạn <= 179 ngày
            var expiringRows = (await _medicineRepository.GetExpiringBatchesAsync(179)).ToList();
            ExpiryAlerts.Clear();

            int redCount = 0;
            int orangeCount = 0;
            int yellowCount = 0;

            foreach (var (batch, medName, baseUnitName) in expiringRows)
            {
                DateTime.TryParseExact(batch.ExpiryDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expDate);
                int daysRemaining = (int)(expDate.Date - today).TotalDays;

                if (daysRemaining < 30) redCount++;
                else if (daysRemaining < 90) orangeCount++;
                else yellowCount++;

                unitsByMedicine.TryGetValue(batch.MedicineId, out var units);
                var stockText = _stockFormatter.Format(batch.QuantityBase, baseUnitName, units);

                ExpiryAlerts.Add(new ExpiryAlertItemViewModel(OnBatchQuarantined)
                {
                    BatchId = batch.Id,
                    BatchNumber = batch.BatchNumber,
                    MedicineName = medName,
                    ExpiryDate = batch.ExpiryDate,
                    DaysRemaining = daysRemaining,
                    StockDisplay = stockText,
                    IsQuarantined = string.Equals(batch.Status, "Quarantined", StringComparison.OrdinalIgnoreCase)
                });
            }

            ExpiringBatchCount = $"{ExpiryAlerts.Count:N0} lô cảnh báo";
            ExpiringBatchHint = ExpiryAlerts.Count == 0
                ? "Không có lô cận / hết hạn trong 179 ngày tới"
                : $"{redCount} Đỏ (<30d/Hết) • {orangeCount} Cam • {yellowCount} Vàng";

            // FR-01.03: Thuốc dưới ngưỡng tồn tối thiểu
            var lowStockRows = (await _medicineRepository.GetLowStockMedicinesAsync()).ToList();
            LowStockItems.Clear();

            foreach (var (med, availBase) in lowStockRows)
            {
                LowStockItems.Add(new LowStockItemViewModel
                {
                    MedicineCode = med.Code,
                    MedicineName = med.Name,
                    Category = med.Category,
                    CurrentBaseQty = availBase,
                    MinStockBase = med.MinStockBase,
                    BaseUnitName = med.BaseUnitName
                });
            }

            LowStockCount = $"{LowStockItems.Count:N0} mặt hàng";
            LowStockHint = LowStockItems.Count == 0
                ? "Tất cả mặt hàng đều trên ngưỡng an toàn"
                : "Cần lập kế hoạch nhập lô bổ sung";
        }
        catch (Exception ex)
        {
            QuickActionFeedback = $"Lỗi tải dữ liệu tổng quan: {ex.Message}";
        }
    }

    private async void OnBatchQuarantined(ExpiryAlertItemViewModel item)
    {
        if (_medicineRepository is null) return;
        try
        {
            await _medicineRepository.UpdateBatchStatusAsync(item.BatchId, "Quarantined");
            QuickActionFeedback = $"Đã chuyển lô {item.BatchNumber} ({item.MedicineName}) sang trạng thái BIỆT TRỮ — khóa xuất bán FEFO ngay lập tức.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            item.IsQuarantined = false;
            QuickActionFeedback = $"Lỗi chuyển biệt trữ lô {item.BatchNumber}: {ex.Message}";
        }
    }

    public async Task ExecuteBackupAsync(string destinationPath)
    {
        if (_backupService is null) return;
        var (success, message) = await _backupService.BackupDatabaseAsync(destinationPath);
        QuickActionFeedback = success ? $"✓ {message}" : $"⚠ {message}";
    }

    public async Task ExecuteRestoreAsync(string sourcePath)
    {
        if (_backupService is null) return;
        var (success, message) = await _backupService.RestoreDatabaseAsync(sourcePath);
        QuickActionFeedback = success ? $"✓ {message}" : $"⚠ {message}";
        if (success)
        {
            await LoadAsync();
            DatabaseRestored?.Invoke();
        }
    }

    [RelayCommand]
    private void OpenShiftAction()
    {
        RequestOpenShiftDialog?.Invoke();
    }

    [RelayCommand]
    private void BackupDatabase()
    {
        if (!IsAdmin)
        {
            QuickActionFeedback = "Chỉ tài khoản Quản trị viên (Admin) mới được phép sao lưu CSDL.";
            return;
        }
        RequestBackupDatabaseFile?.Invoke();
    }

    [RelayCommand]
    private void RestoreDatabase()
    {
        if (!IsAdmin)
        {
            QuickActionFeedback = "Chỉ tài khoản Quản trị viên (Admin) mới được phép khôi phục CSDL.";
            return;
        }
        RequestRestoreDatabaseFile?.Invoke();
    }
}
