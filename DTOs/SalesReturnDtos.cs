using System.Collections.Generic;

namespace PharmacyManagement.DTOs;

/// <summary>Dòng hàng khách yêu cầu hoàn trả</summary>
public sealed class SalesReturnLineInputDto
{
    public int OriginalInvoiceItemId { get; init; }
    public int BatchId { get; init; }
    public int QtyBaseToReturn { get; init; }
    public bool RestoreToStock { get; init; } = true;
}

/// <summary>Yêu cầu lập phiếu đổi trả hàng một phần hoàn đúng lô gốc</summary>
public sealed class SalesReturnRequestDto
{
    public int OriginalInvoiceId { get; init; }
    public int RequestedByUserId { get; init; }
    public bool IsRequesterAdmin { get; init; }
    public string? AdminApprovalPassword { get; init; }
    public string Reason { get; init; } = string.Empty;
    /// <summary>"Cash" hoặc "Transfer"</summary>
    public string RefundMethod { get; init; } = "Cash";
    public List<SalesReturnLineInputDto> Lines { get; init; } = new();
}

/// <summary>Kết quả thực thi đổi trả hàng nguyên tử</summary>
public sealed class SalesReturnResultDto
{
    public bool IsSuccess { get; init; }
    public bool RequiresAdminApproval { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public int CreatedReturnId { get; init; }
    public long TotalRefundAmount { get; init; }
    public int RestoredLineCount { get; init; }
}
