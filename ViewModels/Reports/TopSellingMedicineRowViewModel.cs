using System;

namespace PharmacyManagement.ViewModels;

public class TopSellingMedicineRowViewModel
{
    public int Rank { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public string SoldQtySummary { get; set; } = string.Empty;
    public long Revenue { get; set; }
    public long CostOfGoods { get; set; }
    public long GrossProfit => Revenue - CostOfGoods;
    public double MarginPercent => Revenue > 0 ? Math.Round(GrossProfit * 100.0 / Revenue, 1) : 0;

    public bool IsOtc => Category == "OTC";
    public bool IsEtc => Category == "ETC";
    public string RevenueFormatted => $"{Revenue:N0} ₫";
    public string CostFormatted => $"{CostOfGoods:N0} ₫";
    public string GrossProfitFormatted => $"{GrossProfit:N0} ₫";
    public string MarginFormatted => $"{MarginPercent:0.0}%";
}
