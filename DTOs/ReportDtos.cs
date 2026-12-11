using System.Collections.Generic;

namespace PharmacyManagement.DTOs;

/// <summary>Thống kê nhanh trong ngày cho 4 thẻ KPI trên Dashboard</summary>
public sealed class TodayKpiDto
{
    public long GrossRevenue { get; set; }
    public long RefundTotal { get; set; }
    public long NetRevenue => GrossRevenue - RefundTotal;
    public int InvoiceCount { get; set; }
    public int CashInvoiceCount { get; set; }
    public int TransferInvoiceCount { get; set; }
}

/// <summary>Dòng hóa đơn trong danh sách lịch sử & đổi trả</summary>
public sealed class InvoiceHistoryDto
{
    public int Id { get; set; }
    public string InvoiceCode { get; set; } = string.Empty;
    public int ShiftId { get; set; }
    public int CashierId { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? DoctorName { get; set; }
    public string? PrescriptionImagePath { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public long CashReceived { get; set; }
    public long TotalPreTax { get; set; }
    public long TotalVat { get; set; }
    public long TotalAmount { get; set; }
    public long TotalRefundedAmount { get; set; }
    public int TotalBaseQtySold { get; set; }
    public int TotalBaseQtyReturned { get; set; }
}

/// <summary>Chi tiết từng dòng hóa đơn kèm thông tin lô gốc và số lượng đã hoàn trả lũy kế</summary>
public sealed class InvoiceDetailLineDto
{
    public int InvoiceItemId { get; set; }
    public int InvoiceId { get; set; }
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string BaseUnitName { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public int ConversionRate { get; set; } = 1;
    public int QtySold { get; set; }
    public int QtyBaseUnit { get; set; }
    public int QtyBaseAlreadyReturned { get; set; }
    public int VatRate { get; set; }
    public long PreTaxAmount { get; set; }
    public long VatAmount { get; set; }
    public long FinalAmount { get; set; }
    public long UnitCostBase100 { get; set; }
}

/// <summary>Top thuốc bán chạy & đóng góp lãi gộp cao nhất</summary>
public sealed class TopMedicineProfitDto
{
    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public string BaseUnitName { get; set; } = "Viên";
    public int TotalBaseSold { get; set; }
    public long GrossRevenue { get; set; }
    public long CostOfGoodsSold { get; set; }
    public long RefundAmount { get; set; }
    public long NetRevenue => GrossRevenue - RefundAmount;
    public long GrossProfit => NetRevenue - CostOfGoodsSold;
}

/// <summary>Báo cáo tổng hợp doanh thu, giá vốn, lãi gộp và phân tích kênh bán</summary>
public sealed class FinancialReportDto
{
    public long GrossRevenue { get; set; }
    public long RefundTotal { get; set; }
    public long NetRevenue => GrossRevenue - RefundTotal;
    public long CostOfGoodsSold { get; set; }
    public long GrossProfit => NetRevenue - CostOfGoodsSold;

    public long CashRevenue { get; set; }
    public long TransferRevenue { get; set; }
    public long OtcRevenue { get; set; }
    public long EtcRevenue { get; set; }
    public int InvoiceCount { get; set; }

    public List<TopMedicineProfitDto> TopMedicines { get; set; } = new();
}

/// <summary>Dòng xuất CSV chi tiết hóa đơn</summary>
public sealed class InvoiceExportRowDto
{
    public string InvoiceCode { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string CashierName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string BatchNumber { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public int QtySold { get; set; }
    public int QtyBaseUnit { get; set; }
    public int VatRate { get; set; }
    public long PreTaxAmount { get; set; }
    public long VatAmount { get; set; }
    public long FinalAmount { get; set; }
    public long LineCogs { get; set; }
}
