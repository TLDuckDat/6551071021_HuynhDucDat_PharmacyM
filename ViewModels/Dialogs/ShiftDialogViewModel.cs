using System;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class ShiftDialogViewModel : ViewModelBase
{
    private static readonly IBrush NormalNoteBg = SolidColorBrush.Parse("#FFFFFF");
    private static readonly IBrush WarningNoteBg = SolidColorBrush.Parse("#FEF9C3");

    private readonly ShiftService? _shiftService;
    private readonly UserSession? _userSession;

    private int _openShiftId;

    [ObservableProperty]
    private bool _isCloseShiftMode;

    public bool IsOpenShiftMode => !IsCloseShiftMode;
    public bool CanSwitchToOpen => _openShiftId == 0;
    public bool CanSwitchToClose => _openShiftId > 0;

    [ObservableProperty]
    private string _shiftTitle = "Quản lý & đối soát ca làm việc";

    [ObservableProperty]
    private string _cashierName = string.Empty;

    [ObservableProperty]
    private string _openedAtText = string.Empty;

    // Chế độ Mở ca
    [ObservableProperty]
    private string _openingCashInput = "0";

    [ObservableProperty]
    private string _openShiftNote = string.Empty;

    // Chế độ Chốt ca
    [ObservableProperty]
    private long _openingCashAmount;

    [ObservableProperty]
    private long _systemCashSales;

    [ObservableProperty]
    private long _systemTransferSales;

    [ObservableProperty]
    private long _cashRefundTotal;

    public long ExpectedDrawerCash => OpeningCashAmount + SystemCashSales - CashRefundTotal;

    public string OpeningCashFormatted => $"{OpeningCashAmount:N0} ₫";
    public string SystemCashSalesFormatted => $"{SystemCashSales:N0} ₫";
    public string SystemTransferSalesFormatted => $"{SystemTransferSales:N0} ₫";
    public string CashRefundFormatted => $"-{CashRefundTotal:N0} ₫";
    public string ExpectedDrawerCashFormatted => $"{ExpectedDrawerCash:N0} ₫";

    [ObservableProperty]
    private string _actualCashInput = "0";

    [ObservableProperty]
    private string _explanationNote = string.Empty;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

    public bool ShiftIsOpenResult { get; private set; }
    public string ResultShiftBadgeText { get; private set; } = "○ Chưa mở ca";

    public event Action<bool>? CloseRequested;

    public ShiftDialogViewModel()
    {
    }

    public ShiftDialogViewModel(ShiftService shiftService, UserSession userSession)
    {
        _shiftService = shiftService;
        _userSession = userSession;
        CashierName = userSession.DisplayName;
    }

    /// <summary>Tải thông tin ca hiện tại từ SQLite để quyết định chế độ Mở ca hay Chốt ca</summary>
    public async Task InitializeAsync()
    {
        if (_shiftService is null) return;

        var open = await _shiftService.GetOpenShiftWithCashierAsync();
        if (open is not null)
        {
            var (shift, cashierFullName) = open.Value;
            _openShiftId = shift.Id;
            OpeningCashAmount = shift.OpeningCash;
            SystemCashSales = shift.SystemCash;
            SystemTransferSales = shift.SystemTransfer;
            CashRefundTotal = shift.CashRefundTotal;
            OpenedAtText = shift.OpenedAt;
            CashierName = $"Ca #{shift.Id:D2} • Thu ngân: {cashierFullName} • Mở lúc: {shift.OpenedAt.Replace('T', ' ')}";
            ActualCashInput = ExpectedDrawerCash.ToString();
            IsCloseShiftMode = true;
        }
        else
        {
            _openShiftId = 0;
            OpeningCashAmount = 0;
            SystemCashSales = 0;
            SystemTransferSales = 0;
            CashRefundTotal = 0;
            CashierName = _userSession?.DisplayName ?? CashierName;
            OpeningCashInput = "0";
            IsCloseShiftMode = false;
        }

        OnPropertyChanged(nameof(CanSwitchToOpen));
        OnPropertyChanged(nameof(CanSwitchToClose));
        NotifySummaryProperties();
    }

    public long DiscrepancyAmount
    {
        get
        {
            var cleaned = ActualCashInput.Replace(".", "").Replace(",", "").Trim();
            if (long.TryParse(cleaned, out var actual))
            {
                return actual - ExpectedDrawerCash;
            }
            return -ExpectedDrawerCash;
        }
    }

    public string DiscrepancyFormatted
    {
        get
        {
            var diff = DiscrepancyAmount;
            if (diff == 0) return "0 ₫ (Khớp quỹ)";
            return diff > 0 ? $"+{diff:N0} ₫ (Thừa tiền)" : $"{diff:N0} ₫ (Thiếu hụt)";
        }
    }

    public bool HasDiscrepancy => DiscrepancyAmount != 0;

    /// <summary>UC-04 bước e: Bắt buộc nhập giải trình >= 10 ký tự khi |Chênh lệch| > 20.000 VNĐ</summary>
    public bool RequiresExplanation => Math.Abs(DiscrepancyAmount) > ShiftService.DiscrepancyExplanationThreshold;

    public IBrush ExplanationBackground => RequiresExplanation ? WarningNoteBg : NormalNoteBg;

    public bool CanConfirmCloseShift =>
        !IsBusy && (!RequiresExplanation || (ExplanationNote?.Trim().Length ?? 0) >= ShiftService.MinimumExplanationLength);

    public string ExplanationLabel => RequiresExplanation
        ? $"Giải trình chênh lệch * (bắt buộc tối thiểu {ShiftService.MinimumExplanationLength} ký tự do lệch > 20.000 ₫)"
        : "Ghi chú bàn giao / giải trình chênh lệch (bắt buộc nếu lệch > 20.000 ₫)";

    partial void OnIsCloseShiftModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsOpenShiftMode));
        ValidationMessage = string.Empty;
    }

    partial void OnOpeningCashAmountChanged(long value) => NotifySummaryProperties();
    partial void OnSystemCashSalesChanged(long value) => NotifySummaryProperties();
    partial void OnSystemTransferSalesChanged(long value) => NotifySummaryProperties();
    partial void OnCashRefundTotalChanged(long value) => NotifySummaryProperties();

    partial void OnActualCashInputChanged(string value)
    {
        NotifyDiscrepancyProperties();
    }

    partial void OnExplanationNoteChanged(string value)
    {
        OnPropertyChanged(nameof(CanConfirmCloseShift));
        if (RequiresExplanation && (value?.Trim().Length ?? 0) >= ShiftService.MinimumExplanationLength)
        {
            ValidationMessage = string.Empty;
        }
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanConfirmCloseShift));
    }

    partial void OnValidationMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    private void NotifySummaryProperties()
    {
        OnPropertyChanged(nameof(OpeningCashFormatted));
        OnPropertyChanged(nameof(SystemCashSalesFormatted));
        OnPropertyChanged(nameof(SystemTransferSalesFormatted));
        OnPropertyChanged(nameof(CashRefundFormatted));
        OnPropertyChanged(nameof(ExpectedDrawerCash));
        OnPropertyChanged(nameof(ExpectedDrawerCashFormatted));
        NotifyDiscrepancyProperties();
    }

    private void NotifyDiscrepancyProperties()
    {
        OnPropertyChanged(nameof(DiscrepancyAmount));
        OnPropertyChanged(nameof(DiscrepancyFormatted));
        OnPropertyChanged(nameof(HasDiscrepancy));
        OnPropertyChanged(nameof(RequiresExplanation));
        OnPropertyChanged(nameof(ExplanationBackground));
        OnPropertyChanged(nameof(ExplanationLabel));
        OnPropertyChanged(nameof(CanConfirmCloseShift));
    }

    [RelayCommand]
    private void SwitchToOpenMode()
    {
        if (!CanSwitchToOpen) return;
        IsCloseShiftMode = false;
    }

    [RelayCommand]
    private void SwitchToCloseMode()
    {
        if (!CanSwitchToClose) return;
        IsCloseShiftMode = true;
    }

    [RelayCommand]
    private async Task ConfirmOpenShiftAsync()
    {
        if (IsBusy) return;

        var cleaned = OpeningCashInput.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleaned, out var openingCash) || openingCash < 0)
        {
            ValidationMessage = "Quỹ tiền mặt đầu ca không hợp lệ.";
            return;
        }

        if (_shiftService is null || _userSession?.CurrentUser is null)
        {
            ValidationMessage = "Chưa có phiên đăng nhập hợp lệ để mở ca.";
            return;
        }

        IsBusy = true;
        ValidationMessage = string.Empty;
        try
        {
            var (success, shiftId, error) = await _shiftService.OpenShiftAsync(_userSession.CurrentUser.Id, openingCash);
            if (!success)
            {
                ValidationMessage = error;
                return;
            }

            ShiftIsOpenResult = true;
            ResultShiftBadgeText = $"● Ca #{shiftId:D2}: Đang mở";
            CloseRequested?.Invoke(true);
        }
        catch (Exception ex)
        {
            ValidationMessage = $"Lỗi mở ca làm việc: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ConfirmCloseShiftAsync()
    {
        if (IsBusy) return;

        var cleaned = ActualCashInput.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleaned, out var actual) || actual < 0)
        {
            ValidationMessage = "Vui lòng nhập số tiền thực kiểm hợp lệ.";
            return;
        }

        if (_shiftService is null || _openShiftId <= 0)
        {
            ValidationMessage = "Không tìm thấy ca làm việc đang mở.";
            return;
        }

        IsBusy = true;
        ValidationMessage = string.Empty;
        try
        {
            var (success, _, error) = await _shiftService.CloseShiftAsync(_openShiftId, actual, ExplanationNote);
            if (!success)
            {
                ValidationMessage = error;
                return;
            }

            ShiftIsOpenResult = false;
            ResultShiftBadgeText = "○ Chưa mở ca";
            CloseRequested?.Invoke(true);
        }
        catch (Exception ex)
        {
            ValidationMessage = $"Lỗi chốt ca làm việc: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(false);
    }
}
