namespace PharmacyManagement.ViewModels;

public class MedicineUnitRowViewModel
{
    public int Id { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public int ConversionRate { get; set; } = 1;
    public string Barcode { get; set; } = string.Empty;
    public long SalePrice { get; set; }
    public bool IsBaseUnit { get; set; }

    public string ConversionDisplay => IsBaseUnit ? "1 (Đơn vị cơ sở)" : $"1 {UnitName} = {ConversionRate} ĐVCS";
    public string SalePriceFormatted => $"{SalePrice:N0} ₫";
    public string RoleBadge => IsBaseUnit ? "Cơ sở" : "Quy đổi";
}
