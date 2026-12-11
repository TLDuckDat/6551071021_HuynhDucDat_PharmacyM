namespace PharmacyManagement.DTOs;

/// <summary>Kết quả tính thuế GTGT ngược sau khi làm tròn về bội số 100 VNĐ (BR-06)</summary>
public sealed record TaxLineResult(
    long RawAmount,
    long FinalAmount,
    long PreTaxAmount,
    long VatAmount);
