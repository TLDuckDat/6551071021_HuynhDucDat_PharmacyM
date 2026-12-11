using System.Collections.Generic;
using PharmacyManagement.Models;

namespace PharmacyManagement.DTOs;

/// <summary>Dữ liệu đầu vào của một dòng thuốc trong giỏ hàng gửi xuống CheckoutService</summary>
public sealed class CheckoutCartLineDto
{
    public int MedicineId { get; init; }
    public string MedicineName { get; init; } = string.Empty;
    public string Category { get; init; } = "OTC";
    public int VatRate { get; init; }
    public string BaseUnitName { get; init; } = "Viên";
    public int UnitId { get; init; }
    public string UnitName { get; init; } = string.Empty;
    public int ConversionRate { get; init; } = 1;
    public int Quantity { get; init; }
    public long UnitSalePrice { get; init; }
}

/// <summary>Yêu cầu thanh toán hóa đơn tại quầy POS</summary>
public sealed class CheckoutRequestDto
{
    public int CashierId { get; init; }
    public string CashierName { get; init; } = string.Empty;
    public string? CustomerName { get; init; }
    public string? DoctorName { get; init; }
    public string? SourcePrescriptionImagePath { get; init; }
    /// <summary>"Cash" hoặc "Transfer"</summary>
    public string PaymentMethod { get; init; } = "Cash";
    public long CashReceived { get; init; }
    public List<CheckoutCartLineDto> Lines { get; init; } = new();
}

/// <summary>Chi tiết một dòng thực xuất theo lô dùng để hiển thị hóa đơn bán lẻ</summary>
public sealed class CheckoutReceiptLineDto
{
    public string MedicineName { get; init; } = string.Empty;
    public string UnitName { get; init; } = string.Empty;
    public int QtySold { get; init; }
    public int QtyBaseUnit { get; init; }
    public string BaseUnitName { get; init; } = string.Empty;
    public string BatchNumber { get; init; } = string.Empty;
    public string ExpiryDate { get; init; } = string.Empty;
    public int VatRate { get; init; }
    public long UnitPrice { get; init; }
    public long PreTaxAmount { get; init; }
    public long VatAmount { get; init; }
    public long FinalAmount { get; init; }
}

/// <summary>Kết quả thực thi giao dịch thanh toán POS nguyên tử</summary>
public sealed class CheckoutResultDto
{
    public bool IsSuccess { get; init; }
    public bool IsConcurrencyConflict { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public Invoice? CreatedInvoice { get; init; }
    public List<CheckoutReceiptLineDto> ReceiptLines { get; init; } = new();
    public long ChangeAmount { get; init; }
}
