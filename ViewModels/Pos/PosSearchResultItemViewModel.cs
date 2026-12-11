using System;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

/// <summary>Một mục kết quả gợi ý khi tìm kiếm nhanh thuốc trên màn hình POS</summary>
public partial class PosSearchResultItemViewModel
{
    private readonly Action<PosSearchResultItemViewModel>? _onSelect;

    public PosSearchResultItemViewModel(Action<PosSearchResultItemViewModel>? onSelect = null)
    {
        _onSelect = onSelect;
    }

    public int MedicineId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ActiveIngredient { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int VatRate { get; set; }
    public int AvailableBaseQty { get; set; }
    public string FormattedStock { get; set; } = string.Empty;
    public string BasePriceFormatted { get; set; } = string.Empty;

    public bool IsOtc => Category == "OTC";
    public bool IsEtc => Category == "ETC";
    public bool HasStock => AvailableBaseQty > 0;

    [RelayCommand]
    private void Select() => _onSelect?.Invoke(this);
}
