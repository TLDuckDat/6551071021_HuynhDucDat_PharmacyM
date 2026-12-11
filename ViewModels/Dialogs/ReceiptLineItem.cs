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
