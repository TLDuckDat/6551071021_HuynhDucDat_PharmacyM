using System;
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
