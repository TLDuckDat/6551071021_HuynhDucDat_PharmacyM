using System;

namespace PharmacyManagement.ViewModels;

public class LowStockItemViewModel
{
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int CurrentBaseQty { get; set; }
    public int MinStockBase { get; set; }
    public string BaseUnitName { get; set; } = "Viên";

    public string CurrentStockText => $"{CurrentBaseQty} {BaseUnitName}";
    public string MinStockText => $"{MinStockBase} {BaseUnitName}";
    public string DeficitText => $"Thiếu {Math.Max(0, MinStockBase - CurrentBaseQty)} {BaseUnitName}";
}
