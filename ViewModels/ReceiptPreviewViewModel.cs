using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public class ReceiptLineItem
{
    public string MedicineName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string BatchInfo { get; set; } = string.Empty;
    public int VatRate { get; set; }
    public long UnitPrice { get; set; }
    public long LineTotal { get; set; }

    public string QtyAndUnit => $"{Quantity} {UnitName}";
    public string UnitPriceFormatted => $"{UnitPrice:N0}";
    public string LineTotalFormatted => $"{LineTotal:N0}";
    public string VatRateDisplay => $"{VatRate}%";
}

public class ReceiptVatSummaryRow
{
    public string VatGroupLabel { get; set; } = string.Empty;
    public long PreTaxAmount { get; set; }
    public long VatAmount { get; set; }
    public long SubTotal { get; set; }

    public string PreTaxFormatted => $"{PreTaxAmount:N0} ₫";
    public string VatFormatted => $"{VatAmount:N0} ₫";
    public string SubTotalFormatted => $"{SubTotal:N0} ₫";
}

public partial class ReceiptPreviewViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _pharmacyName = "NHÀ THUỐC CHUẨN GPP PHARMACYM";

    [ObservableProperty]
    private string _pharmacyAddress = "128 Nguyễn Thị Minh Khai, Quận 3, TP.HCM • ĐT: 028 3930 8899";

    [ObservableProperty]
    private string _invoiceCode = "HD-20261207-0049";

    [ObservableProperty]
    private string _createdAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");

    [ObservableProperty]
    private string _cashierName = "DS. Nguyễn Minh Quân";

    [ObservableProperty]
    private string _customerName = "Khách lẻ (Bệnh nhân: Lê Hoàng Nam)";

    [ObservableProperty]
    private string _doctorInfo = "BS.CKI Phạm Văn Hùng — BV Đại học Y Dược";

    [ObservableProperty]
    private string _paymentMethod = "Tiền mặt";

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
        LoadDefaultSample();
    }

    public void LoadDefaultSample()
    {
        Items.Clear();
        Items.Add(new ReceiptLineItem
        {
            MedicineName = "Augmentin 1g (GSK)",
            UnitName = "Hộp",
            Quantity = 1,
            BatchInfo = "Lô: B2504A (HSD: 15/08/2027)",
            VatRate = 5,
            UnitPrice = 245_000,
            LineTotal = 245_000
        });
        Items.Add(new ReceiptLineItem
        {
            MedicineName = "Panadol Extra Đỏ",
            UnitName = "Vỉ",
            Quantity = 2,
            BatchInfo = "Lô: P2411 (1v) + P2503 (1v)",
            VatRate = 5,
            UnitPrice = 22_000,
            LineTotal = 44_000
        });
        Items.Add(new ReceiptLineItem
        {
            MedicineName = "Viên sủi Berocca Performance",
            UnitName = "Tuýp",
            Quantity = 1,
            BatchInfo = "Lô: BR2501 (HSD: 30/06/2027)",
            VatRate = 8,
            UnitPrice = 96_000,
            LineTotal = 96_000
        });
        Items.Add(new ReceiptLineItem
        {
            MedicineName = "Nước súc miệng Listerine Cool Mint 250ml",
            UnitName = "Chai",
            Quantity = 1,
            BatchInfo = "Lô: LS2502 (HSD: 10/11/2028)",
            VatRate = 10,
            UnitPrice = 66_000,
            LineTotal = 66_000
        });

        VatSummaryRows.Clear();
        VatSummaryRows.Add(new ReceiptVatSummaryRow
        {
            VatGroupLabel = "Thuế suất 5% (Thuốc điều trị)",
            PreTaxAmount = 275_238,
            VatAmount = 13_762,
            SubTotal = 289_000
        });
        VatSummaryRows.Add(new ReceiptVatSummaryRow
        {
            VatGroupLabel = "Thuế suất 8% (TPCN / Vitamin)",
            PreTaxAmount = 88_889,
            VatAmount = 7_111,
            SubTotal = 96_000
        });
        VatSummaryRows.Add(new ReceiptVatSummaryRow
        {
            VatGroupLabel = "Thuế suất 10% (Vật tư / Chăm sóc)",
            PreTaxAmount = 60_000,
            VatAmount = 6_000,
            SubTotal = 66_000
        });

        TotalPreTax = 424_127;
        TotalVat = 26_873;
        GrandTotal = 451_000;
        CashReceived = 500_000;
        ChangeAmount = 49_000;
    }

    [RelayCommand]
    private void Close()
    {
        CloseRequested?.Invoke();
    }
}
