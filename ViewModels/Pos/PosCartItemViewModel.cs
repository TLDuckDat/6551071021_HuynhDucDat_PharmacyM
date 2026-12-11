using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class PosCartItemViewModel : ObservableObject
{
    private readonly Action _onCartChanged;
    private readonly Action<PosCartItemViewModel> _onRemove;
    private readonly FefoService _fefoService;
    private readonly TaxRoundingService _taxRoundingService;

    private IReadOnlyList<MedicineBatch> _candidateBatches = Array.Empty<MedicineBatch>();

    public PosCartItemViewModel(
        Action onCartChanged,
        Action<PosCartItemViewModel> onRemove,
        FefoService fefoService,
        TaxRoundingService taxRoundingService)
    {
        _onCartChanged = onCartChanged;
        _onRemove = onRemove;
        _fefoService = fefoService;
        _taxRoundingService = taxRoundingService;
    }

    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string ActiveIngredient { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int VatRate { get; set; } = 5;
    public string BaseUnitName { get; set; } = "Viên";

    public ObservableCollection<PosUnitOption> AvailableUnits { get; } = new();

    [ObservableProperty]
    private PosUnitOption? _selectedUnit;

    [ObservableProperty]
    private int _quantity = 1;

    public FefoAllocationResult CurrentAllocation { get; private set; } = new();
    public TaxLineResult CurrentTax { get; private set; } = new(0, 0, 0, 0);

    public bool IsEtc => Category == "ETC";
    public bool IsOtc => Category == "OTC";
    public bool IsStockSufficient => CurrentAllocation.IsSuccess;
    public string VatDisplay => $"{VatRate}%";

    public int TotalBaseQty => Quantity * (SelectedUnit?.ConversionRate ?? 1);
    public long UnitPrice => SelectedUnit?.UnitPrice ?? 0;
    public long LineTotal => CurrentTax.FinalAmount;
    public long PreTaxAmount => CurrentTax.PreTaxAmount;
    public long VatAmount => CurrentTax.VatAmount;

    public string UnitPriceFormatted => $"{UnitPrice:N0} ₫";
    public string LineTotalFormatted => $"{LineTotal:N0} ₫";
    public string FefoBatchPreview => _fefoService.BuildPreviewText(CurrentAllocation, BaseUnitName);

    public void SetCandidateBatches(IReadOnlyList<MedicineBatch> batches)
    {
        _candidateBatches = batches;
        RecomputeLine();
    }

    public void RecomputeLine()
    {
        CurrentTax = _taxRoundingService.CalculateLine(Quantity, UnitPrice, VatRate);
        CurrentAllocation = _fefoService.AllocateFromBatches(_candidateBatches, TotalBaseQty);
        NotifyComputed();
    }

    partial void OnSelectedUnitChanged(PosUnitOption? value)
    {
        RecomputeLine();
        _onCartChanged();
    }

    partial void OnQuantityChanged(int value)
    {
        if (value < 1)
        {
            _quantity = 1;
            OnPropertyChanged(nameof(Quantity));
        }

        RecomputeLine();
        _onCartChanged();
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(TotalBaseQty));
        OnPropertyChanged(nameof(UnitPrice));
        OnPropertyChanged(nameof(UnitPriceFormatted));
        OnPropertyChanged(nameof(LineTotal));
        OnPropertyChanged(nameof(PreTaxAmount));
        OnPropertyChanged(nameof(VatAmount));
        OnPropertyChanged(nameof(LineTotalFormatted));
        OnPropertyChanged(nameof(FefoBatchPreview));
        OnPropertyChanged(nameof(IsStockSufficient));
    }

    [RelayCommand]
    private void IncreaseQty() => Quantity++;

    [RelayCommand]
    private void DecreaseQty()
    {
        if (Quantity > 1) Quantity--;
    }

    [RelayCommand]
    private void Remove() => _onRemove(this);
}
