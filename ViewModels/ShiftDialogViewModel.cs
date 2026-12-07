using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class ShiftDialogViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _isCloseShiftMode = true;

    public bool IsOpenShiftMode => !IsCloseShiftMode;

    [ObservableProperty]
    private string _shiftTitle = "Ca #01 — Khai báo / Đối soát Ca làm việc";

    [ObservableProperty]
    private string _cashierName = "DS. Nguyễn Minh Quân (Admin)";

    [ObservableProperty]
    private string _openedAtText = "07/12/2026 07:30";

    // Chế độ Mở ca
    [ObservableProperty]
    private string _openingCashInput = "2000000";

    [ObservableProperty]
    private string _openShiftNote = "Tiền lẻ đầu ca chuẩn bị tại quầy số 1";

    // Chế độ Chốt ca (dữ liệu hệ thống mẫu)
    public long OpeningCashAmount { get; } = 2_000_000;
    public long SystemCashSales { get; } = 9_450_000;
    public long SystemTransferSales { get; } = 5_400_000;
    public long CashRefundTotal { get; } = 320_000;

    public long ExpectedDrawerCash => OpeningCashAmount + SystemCashSales - CashRefundTotal;

    public string OpeningCashFormatted => $"{OpeningCashAmount:N0} ₫";
    public string SystemCashSalesFormatted => $"{SystemCashSales:N0} ₫";
    public string SystemTransferSalesFormatted => $"{SystemTransferSales:N0} ₫";
    public string CashRefundFormatted => $"-{CashRefundTotal:N0} ₫";
    public string ExpectedDrawerCashFormatted => $"{ExpectedDrawerCash:N0} ₫";

    [ObservableProperty]
    private string _actualCashInput = "11130000";

    [ObservableProperty]
    private string _explanationNote = string.Empty;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

    public bool ShiftIsOpenResult { get; private set; } = true;
    public string ResultShiftBadgeText { get; private set; } = "● Ca #01: Đang mở";

    public event Action<bool>? CloseRequested;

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

    partial void OnIsCloseShiftModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsOpenShiftMode));
        ValidationMessage = string.Empty;
    }

    partial void OnActualCashInputChanged(string value)
    {
        OnPropertyChanged(nameof(DiscrepancyAmount));
        OnPropertyChanged(nameof(DiscrepancyFormatted));
        OnPropertyChanged(nameof(HasDiscrepancy));
    }

    partial void OnValidationMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    [RelayCommand]
    private void SwitchToOpenMode()
    {
        IsCloseShiftMode = false;
    }

    [RelayCommand]
    private void SwitchToCloseMode()
    {
        IsCloseShiftMode = true;
    }

    [RelayCommand]
    private void ConfirmOpenShift()
    {
        var cleaned = OpeningCashInput.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleaned, out var openingCash) || openingCash < 0)
        {
            ValidationMessage = "Quỹ tiền mặt đầu ca không hợp lệ.";
            return;
        }

        ShiftIsOpenResult = true;
        ResultShiftBadgeText = "● Ca #02: Đang mở";
        CloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void ConfirmCloseShift()
    {
        var cleaned = ActualCashInput.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleaned, out var actual) || actual < 0)
        {
            ValidationMessage = "Vui lòng nhập số tiền thực kiểm hợp lệ.";
            return;
        }

        if (DiscrepancyAmount != 0 && string.IsNullOrWhiteSpace(ExplanationNote))
        {
            ValidationMessage = "Có chênh lệch quỹ! Bắt buộc nhập ghi chú giải trình trước khi chốt ca.";
            return;
        }

        ShiftIsOpenResult = false;
        ResultShiftBadgeText = "○ Ca #01: Đã chốt";
        CloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(false);
    }
}
