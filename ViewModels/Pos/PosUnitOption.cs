namespace PharmacyManagement.ViewModels;

public class PosUnitOption
{
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public int ConversionRate { get; set; } = 1;
    public long UnitPrice { get; set; }
    public int AvailableUnits { get; set; }

    public override string ToString() => $"{UnitName} (tồn {AvailableUnits:N0} • {UnitPrice:N0}₫)";
}
