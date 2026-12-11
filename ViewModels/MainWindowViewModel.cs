using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private static readonly IBrush OpenBadgeBg = SolidColorBrush.Parse("#064E3B");
    private static readonly IBrush ClosedBadgeBg = SolidColorBrush.Parse("#451A03");
    private static readonly IBrush OpenBadgeBorder = SolidColorBrush.Parse("#10B981");
    private static readonly IBrush ClosedBadgeBorder = SolidColorBrush.Parse("#F59E0B");
    private static readonly IBrush OpenBadgeFg = SolidColorBrush.Parse("#6EE7B7");
    private static readonly IBrush ClosedBadgeFg = SolidColorBrush.Parse("#FCD34D");

    private readonly ShiftService? _shiftService;

    public DashboardViewModel DashboardVm { get; }
    public InventoryViewModel InventoryVm { get; }
    public PosSalesViewModel PosSalesVm { get; }
    public ReportReturnViewModel ReportReturnVm { get; }

    [ObservableProperty]
    private string _title = "PharmacyM — Hệ thống quản lý nhà thuốc chuẩn GPP";

    [ObservableProperty]
    private string _dbStatusMessage = "Kết nối SQLite WAL sẵn sàng";

    [ObservableProperty]
    private string _currentUserDisplay = "Chưa đăng nhập";

    [ObservableProperty]
    private string _currentRole = string.Empty;

    [ObservableProperty]
    private bool _isAdmin = true;

    [ObservableProperty]
    private string _shiftStatusText = "○ Chưa mở ca";

    [ObservableProperty]
    private bool _isShiftOpen;

    [ObservableProperty]
    private ViewModelBase _currentPage;

    [ObservableProperty]
    private int _activeNavIndex;

    public bool IsDashboardActive => ActiveNavIndex == 0;
    public bool IsInventoryActive => ActiveNavIndex == 1;
    public bool IsPosActive => ActiveNavIndex == 2;
    public bool IsReportActive => ActiveNavIndex == 3;

    // Phân quyền điều hướng: Cashier xem Kho ở chế độ Read-only (Ma trận mục 3.2 SRS)
    public string InventoryNavLabel => IsAdmin ? "2. Kho & lô thuốc" : "1. Kho thuốc (Xem)";
    public string PosNavLabel => IsAdmin ? "3. Bán hàng POS" : "2. Bán hàng POS";
    public string ReportNavLabel => IsAdmin ? "4. Hóa đơn & báo cáo" : "3. Hóa đơn & đổi trả";

    public IBrush ShiftBadgeBackground => IsShiftOpen ? OpenBadgeBg : ClosedBadgeBg;
    public IBrush ShiftBadgeBorder => IsShiftOpen ? OpenBadgeBorder : ClosedBadgeBorder;
    public IBrush ShiftBadgeForeground => IsShiftOpen ? OpenBadgeFg : ClosedBadgeFg;

    public event Action? RequestOpenShiftDialog;
    public event Action? RequestLogout;

    public MainWindowViewModel()
        : this(new DashboardViewModel(), new InventoryViewModel(), new PosSalesViewModel(), new ReportReturnViewModel(), null)
    {
    }

    public MainWindowViewModel(
        DashboardViewModel dashboardVm,
        InventoryViewModel inventoryVm,
        PosSalesViewModel posSalesVm,
        ReportReturnViewModel reportReturnVm,
        ShiftService? shiftService)
    {
        DashboardVm = dashboardVm;
        InventoryVm = inventoryVm;
        PosSalesVm = posSalesVm;
        ReportReturnVm = reportReturnVm;
        _shiftService = shiftService;

        DashboardVm.RequestOpenShiftDialog += OnDashboardOpenShiftRequested;
        DashboardVm.DatabaseRestored += OnDatabaseRestored;

        _currentPage = DashboardVm;
        _activeNavIndex = 0;
    }

    private void OnDashboardOpenShiftRequested()
    {
        RequestOpenShiftDialog?.Invoke();
    }

    private void OnDatabaseRestored()
    {
        _ = RefreshShiftStateAsync();
    }

    public void DetachEvents()
    {
        DashboardVm.RequestOpenShiftDialog -= OnDashboardOpenShiftRequested;
        DashboardVm.DatabaseRestored -= OnDatabaseRestored;
    }

    public void ApplyAuthenticatedUser(User user)
    {
        CurrentRole = user.Role;
        IsAdmin = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase);
        CurrentUserDisplay = $"{user.FullName} - {(IsAdmin ? "Admin" : "Thu ngân")}";
        ReportReturnVm.CanViewProfitReport = IsAdmin;

        // Điều hướng màn hình khởi đầu theo vai trò
        if (IsAdmin)
        {
            CurrentPage = DashboardVm;
            ActiveNavIndex = 0;
        }
        else
        {
            CurrentPage = PosSalesVm;
            ActiveNavIndex = 2;
        }
    }

    /// <summary>Đồng bộ trạng thái ca mở và nạp dữ liệu màn hình khởi đầu sau khi MainWindow hiển thị</summary>
    public async Task InitializeAfterOpenAsync()
    {
        await RefreshShiftStateAsync();
        await SafeLoadPageAsync(CurrentPage);

        // UC-04 bước a: Nếu chưa có ca đang mở khi đăng nhập, tự động bật hộp thoại mở ca
        if (!IsShiftOpen)
        {
            RequestOpenShiftDialog?.Invoke();
        }
    }

    public async Task RefreshShiftStateAsync()
    {
        if (_shiftService is null) return;

        try
        {
            var openShift = await _shiftService.GetOpenShiftAsync();
            if (openShift is not null)
            {
                ApplyShiftState(true, $"● Ca #{openShift.Id:D2}: Đang mở");
            }
            else
            {
                ApplyShiftState(false, "○ Chưa mở ca");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Shift Refresh Error] {ex}");
        }
    }

    partial void OnIsAdminChanged(bool value)
    {
        OnPropertyChanged(nameof(InventoryNavLabel));
        OnPropertyChanged(nameof(PosNavLabel));
        OnPropertyChanged(nameof(ReportNavLabel));
    }

    partial void OnActiveNavIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsDashboardActive));
        OnPropertyChanged(nameof(IsInventoryActive));
        OnPropertyChanged(nameof(IsPosActive));
        OnPropertyChanged(nameof(IsReportActive));
    }

    partial void OnIsShiftOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(ShiftBadgeBackground));
        OnPropertyChanged(nameof(ShiftBadgeBorder));
        OnPropertyChanged(nameof(ShiftBadgeForeground));
    }

    public void ApplyShiftState(bool isOpen, string badgeText)
    {
        IsShiftOpen = isOpen;
        ShiftStatusText = badgeText;
    }

    [RelayCommand]
    private void NavigateDashboard()
    {
        if (!IsAdmin) return;
        CurrentPage = DashboardVm;
        ActiveNavIndex = 0;
        _ = SafeLoadPageAsync(DashboardVm);
    }

    [RelayCommand]
    private void NavigateInventory()
    {
        CurrentPage = InventoryVm;
        ActiveNavIndex = 1;
        _ = SafeLoadPageAsync(InventoryVm);
    }

    [RelayCommand]
    private void NavigatePos()
    {
        CurrentPage = PosSalesVm;
        ActiveNavIndex = 2;
        _ = SafeLoadPageAsync(PosSalesVm);
    }

    [RelayCommand]
    private void NavigateReports()
    {
        CurrentPage = ReportReturnVm;
        ActiveNavIndex = 3;
        _ = SafeLoadPageAsync(ReportReturnVm);
    }

    [RelayCommand]
    private void OpenShiftDialog()
    {
        RequestOpenShiftDialog?.Invoke();
    }

    [RelayCommand]
    private void Logout()
    {
        RequestLogout?.Invoke();
    }

    private static async Task SafeLoadPageAsync(ViewModelBase page)
    {
        try
        {
            await page.LoadAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Page Load Error] {ex}");
        }
    }
}
