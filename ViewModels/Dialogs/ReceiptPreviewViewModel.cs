using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class ReceiptPreviewViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _pharmacyName = "NHÀ THUỐC CHUẨN GPP PHARMACYM";

    [ObservableProperty]
    private string _pharmacyAddress = string.Empty;

    [ObservableProperty]
    private string _invoiceCode = string.Empty;

    [ObservableProperty]
    private string _createdAt = string.Empty;

    [ObservableProperty]
    private string _cashierName = string.Empty;

    [ObservableProperty]
    private string _customerName = string.Empty;

    [ObservableProperty]
    private string _doctorInfo = string.Empty;

    [ObservableProperty]
    private string _paymentMethod = string.Empty;

    public ObservableCollection<ReceiptLineItem> Items { get; } = new();
    public ObservableCollection<ReceiptVatSummaryRow> VatSummaryRows { get; } = new();

    [ObservableProperty]
    private long _totalPreTax;

    [ObservableProperty]
    private long _totalVat;

    [ObservableProperty]
    private long _grandTotal;

    [ObservableProperty]
    private long _cashReceived;

    [ObservableProperty]
    private long _changeAmount;

    public string TotalPreTaxFormatted => $"{TotalPreTax:N0} ₫";
    public string TotalVatFormatted => $"{TotalVat:N0} ₫";
    public string GrandTotalFormatted => $"{GrandTotal:N0} ₫";
    public string CashReceivedFormatted => $"{CashReceived:N0} ₫";
    public string ChangeAmountFormatted => $"{ChangeAmount:N0} ₫";
    public bool HasDoctorInfo => !string.IsNullOrWhiteSpace(DoctorInfo);

    public event Action? CloseRequested;

    public ReceiptPreviewViewModel()
    {
    }

    [RelayCommand]
    private void Close()
    {
        CloseRequested?.Invoke();
    }
}
