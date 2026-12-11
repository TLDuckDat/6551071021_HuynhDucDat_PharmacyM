using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class MedicineCatalogItemViewModel : ObservableObject
{
    private readonly Action<MedicineCatalogItemViewModel>? _onEdit;
    private readonly Action<MedicineCatalogItemViewModel>? _onDelete;

    public MedicineCatalogItemViewModel(
        Action<MedicineCatalogItemViewModel>? onEdit = null,
        Action<MedicineCatalogItemViewModel>? onDelete = null)
    {
        _onEdit = onEdit;
        _onDelete = onDelete;
    }

    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ActiveIngredient { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int VatRate { get; set; } = 5;
    public string BaseUnitName { get; set; } = "Viên";
    public int MinStockBase { get; set; } = 50;
    public string FormattedStock { get; set; } = string.Empty;
    public bool CanEdit { get; set; } = true;

    public bool IsOtc => Category == "OTC";
    public bool IsEtc => Category == "ETC";
    public string VatDisplay => $"{VatRate}%";

    public List<MedicineUnitRowViewModel> Units { get; } = new();
    public List<MedicineBatchRowViewModel> Batches { get; } = new();

    [RelayCommand]
    private void Edit() => _onEdit?.Invoke(this);

    [RelayCommand]
    private void Delete() => _onDelete?.Invoke(this);
}
