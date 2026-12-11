namespace PharmacyManagement.ViewModels;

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
