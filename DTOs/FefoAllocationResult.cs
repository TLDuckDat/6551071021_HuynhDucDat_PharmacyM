using System.Collections.Generic;

namespace PharmacyManagement.DTOs;

/// <summary>Một lát phân bổ tồn kho từ một lô cụ thể theo thứ tự FEFO</summary>
public sealed record FefoBatchSlice(
    int BatchId,
    string BatchNumber,
    string ExpiryDate,
    int QtyBaseAllocated,
    long ImportPricePerBase100,
    int BatchVersion);

/// <summary>Kết quả phân bổ tồn kho FEFO cho một dòng thuốc cần bán</summary>
public sealed class FefoAllocationResult
{
    public bool IsSuccess { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public int RequestedBaseQty { get; init; }
    public int TotalAvailableBase { get; init; }
    public List<FefoBatchSlice> Slices { get; init; } = new();
}
