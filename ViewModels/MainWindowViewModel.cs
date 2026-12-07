using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public DashboardViewModel DashboardVm { get; }
    public InventoryViewModel InventoryVm { get; }
    public PosSalesViewModel PosSalesVm { get; }
    public ReportReturnViewModel ReportReturnVm { get; }

    [ObservableProperty]
    private string _title = "PharmacyM — Hệ thống Quản lý Nhà thuốc Chuẩn GPP";

    [ObservableProperty]
    private string _dbStatusMessage = "Kết nối SQLite WAL sẵn sàng";

    [ObservableProperty]
    private string _currentUserDisplay = "DS. Nguyễn Minh Quân - Admin";

    [ObservableProperty]
    private string _shiftStatusText = "● Ca #01: Đang mở";

    [ObservableProperty]
    private bool _isShiftOpen = true;

    [ObservableProperty]
    private ViewModelBase _currentPage;

    [ObservableProperty]
    private int _activeNavIndex;

    public bool IsDashboardActive => ActiveNavIndex == 0;
    public bool IsInventoryActive => ActiveNavIndex == 1;
    public bool IsPosActive => ActiveNavIndex == 2;
    public bool IsReportActive => ActiveNavIndex == 3;

    public IBrush ShiftBadgeBackground => IsShiftOpen
        ? SolidColorBrush.Parse("#064E3B")
        : SolidColorBrush.Parse("#451A03");

    public IBrush ShiftBadgeBorder => IsShiftOpen
        ? SolidColorBrush.Parse("#10B981")
        : SolidColorBrush.Parse("#F59E0B");

    public IBrush ShiftBadgeForeground => IsShiftOpen
        ? SolidColorBrush.Parse("#6EE7B7")
        : SolidColorBrush.Parse("#FCD34D");

    public event Action? RequestOpenShiftDialog;
    public event Action? RequestOpenLoginDialog;

    public MainWindowViewModel()
        : this(new DashboardViewModel(), new InventoryViewModel(), new PosSalesViewModel(), new ReportReturnViewModel())
    {
    }

    public MainWindowViewModel(
        DashboardViewModel dashboardVm,
        InventoryViewModel inventoryVm,
        PosSalesViewModel posSalesVm,
        ReportReturnViewModel reportReturnVm)
    {
        DashboardVm = dashboardVm;
        InventoryVm = inventoryVm;
        PosSalesVm = posSalesVm;
        ReportReturnVm = reportReturnVm;

        DashboardVm.RequestOpenShiftDialog += () => RequestOpenShiftDialog?.Invoke();

        _currentPage = DashboardVm;
        _activeNavIndex = 0;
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
        CurrentPage = DashboardVm;
        ActiveNavIndex = 0;
    }

    [RelayCommand]
    private void NavigateInventory()
    {
        CurrentPage = InventoryVm;
        ActiveNavIndex = 1;
    }

    [RelayCommand]
    private void NavigatePos()
    {
        CurrentPage = PosSalesVm;
        ActiveNavIndex = 2;
    }

    [RelayCommand]
    private void NavigateReports()
    {
        CurrentPage = ReportReturnVm;
        ActiveNavIndex = 3;
    }

    [RelayCommand]
    private void OpenShiftDialog()
    {
        RequestOpenShiftDialog?.Invoke();
    }

    [RelayCommand]
    private void Logout()
    {
        RequestOpenLoginDialog?.Invoke();
    }
}
