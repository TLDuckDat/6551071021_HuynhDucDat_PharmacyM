using System;
using CommunityToolkit.Mvvm.ComponentModel;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class InvoiceReturnLineViewModel : ObservableObject
{
    private readonly Action _onReturnChanged;
    private readonly TaxRoundingService _taxRoundingService;

    public InvoiceReturnLineViewModel(Action onReturnChanged, TaxRoundingService? taxRoundingService = null)
    {
        _onReturnChanged = onReturnChanged;
        _taxRoundingService = taxRoundingService ?? new TaxRoundingService();
    }

    public int InvoiceItemId { get; set; }
    public int BatchId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string BaseUnitName { get; set; } = "Viên";
    public int QtyPurchased { get; set; }
    public int QtyBaseUnit { get; set; }
    public int QtyBaseAlreadyReturned { get; set; }
    public int VatRate { get; set; }
    public long PreTaxAmount { get; set; }
    public long VatAmount { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }

    public int RemainingBaseQty => Math.Max(0, QtyBaseUnit - QtyBaseAlreadyReturned);
    public bool CanReturn => RemainingBaseQty > 0;

    public string QtyPurchasedDisplay => $"{QtyPurchased:N0} {UnitName} ({QtyBaseUnit:N0} {BaseUnitName})";
    public string AlreadyReturnedDisplay => $"{QtyBaseAlreadyReturned:N0} {BaseUnitName}";
    public string RemainingDisplay => $"{RemainingBaseQty:N0} {BaseUnitName}";

    /// <summary>Số lượng đơn vị cơ sở muốn hoàn trả (nhập 0..RemainingBaseQty)</summary>
    [ObservableProperty]
    private int _returnQty;

    [ObservableProperty]
    private bool _restoreToStock = true;

    public string UnitPriceFormatted => $"{UnitPrice:N0} ₫";
    public string LineTotalFormatted => $"{LineTotal:N0} ₫";

    public long RefundLineAmount
    {
        get
        {
            int clamped = Math.Clamp(ReturnQty, 0, RemainingBaseQty);
            return _taxRoundingService.CalculateProportionalRefund(LineTotal, QtyBaseUnit, clamped, QtyBaseAlreadyReturned);
        }
    }

    public string RefundLineFormatted => $"{RefundLineAmount:N0} ₫";

    partial void OnReturnQtyChanged(int value)
    {
        if (value < 0) _returnQty = 0;
        else if (value > RemainingBaseQty) _returnQty = RemainingBaseQty;

        OnPropertyChanged(nameof(ReturnQty));
        OnPropertyChanged(nameof(RefundLineAmount));
        OnPropertyChanged(nameof(RefundLineFormatted));
        _onReturnChanged();
    }
}
