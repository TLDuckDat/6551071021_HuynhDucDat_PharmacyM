using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class MedicineBatchRowViewModel : ObservableObject
{
    private readonly Action<MedicineBatchRowViewModel, string>? _onToggleStatus;

    public MedicineBatchRowViewModel(Action<MedicineBatchRowViewModel, string>? onToggleStatus = null)
    {
        _onToggleStatus = onToggleStatus;
    }

    public int Id { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    /// <summary>Giá vốn 1 đơn vị cơ sở nhân 100 (BR-07)</summary>
    public long ImportPricePerBase100 { get; set; }
    public int QuantityBase { get; set; }
    public string BaseUnitName { get; set; } = "Viên";
    public string SupplierName { get; set; } = string.Empty;
    public bool IsAdmin { get; set; } = true;

    [ObservableProperty]
    private string _status = "Active";

    public string CostFormatted => $"{(ImportPricePerBase100 / 100m):N2} ₫ / {BaseUnitName}";
    public string QuantityBaseDisplay => $"{QuantityBase:N0} {BaseUnitName}";

    private bool IsExpiredByDate => string.CompareOrdinal(ExpiryDate, DateTime.Today.ToString("yyyy-MM-dd")) <= 0;

    /// <summary>Admin có thể khóa Biệt trữ lô Active hoặc mở khóa bán lô Quarantined chưa hết hạn</summary>
    public bool CanToggleQuarantine => IsAdmin && (Status == "Active" || (Status == "Quarantined" && !IsExpiredByDate));

    public string QuarantineActionText => Status switch
    {
        "Active" => "Chuyển Biệt trữ",
        "Quarantined" => IsExpiredByDate ? "Hết hạn" : "Mở khóa bán",
        _ => "Đã hết hạn"
    };

    public IBrush StatusBackground => Status switch
    {
        "Active" => SolidColorBrush.Parse("#DCFCE7"),
        "Quarantined" => SolidColorBrush.Parse("#FFEDD5"),
        _ => SolidColorBrush.Parse("#FEE2E2")
    };

    public IBrush StatusForeground => Status switch
    {
        "Active" => SolidColorBrush.Parse("#15803D"),
        "Quarantined" => SolidColorBrush.Parse("#C2410C"),
        _ => SolidColorBrush.Parse("#B91C1C")
    };

    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(CanToggleQuarantine));
        OnPropertyChanged(nameof(QuarantineActionText));
        OnPropertyChanged(nameof(StatusBackground));
        OnPropertyChanged(nameof(StatusForeground));
    }

    [RelayCommand]
    private void ToggleQuarantine()
    {
        if (!CanToggleQuarantine) return;
        var nextStatus = Status == "Active" ? "Quarantined" : "Active";
        _onToggleStatus?.Invoke(this, nextStatus);
    }
}
