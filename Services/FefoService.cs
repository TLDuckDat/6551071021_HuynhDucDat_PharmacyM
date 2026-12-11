using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Dịch vụ phân bổ tồn kho theo nguyên tắc FEFO — First Expired, First Out (BR-02, BR-03).
/// Tự động lọc bỏ lô hết hạn / biệt trữ và tách dòng nối tiếp khi lô gần hạn nhất không đủ tồn.
/// </summary>
public class FefoService
{
    private readonly MedicineRepository _medicineRepository;

    public FefoService(MedicineRepository medicineRepository)
    {
        _medicineRepository = medicineRepository;
    }

    /// <summary>Tính phân bổ FEFO trực tiếp từ CSDL (hỗ trợ chạy trong SQLite Transaction khi thanh toán)</summary>
    public async Task<FefoAllocationResult> AllocateAsync(
        int medicineId,
        int requiredBaseQty,
        DbConnection? existingConn = null,
        DbTransaction? tx = null)
    {
        var batches = (await _medicineRepository.GetAvailableFefoBatchesAsync(medicineId, existingConn, tx)).ToList();
        return AllocateFromBatches(batches, requiredBaseQty);
    }

    /// <summary>Thuật toán phân bổ FEFO thuần trên danh sách lô khả dụng (dùng cho preview POS & kiểm thử)</summary>
    public FefoAllocationResult AllocateFromBatches(IEnumerable<MedicineBatch> candidateBatches, int requiredBaseQty, DateTime? referenceDate = null)
    {
        var todayIso = (referenceDate ?? DateTime.Today).ToString("yyyy-MM-dd");

        // BR-02 & BR-03: Chỉ lấy lô Active, hạn dùng > hôm nay, còn tồn, ưu tiên ExpiryDate ASC, Id ASC
        var validBatches = candidateBatches
            .Where(b => string.Equals(b.Status, "Active", StringComparison.OrdinalIgnoreCase)
                        && string.CompareOrdinal(b.ExpiryDate, todayIso) > 0
                        && b.QuantityBase > 0)
            .OrderBy(b => b.ExpiryDate, StringComparer.Ordinal)
            .ThenBy(b => b.Id)
            .ToList();

        int totalAvailable = validBatches.Sum(b => b.QuantityBase);

        if (requiredBaseQty <= 0)
        {
            return new FefoAllocationResult
            {
                IsSuccess = false,
                ErrorMessage = "Số lượng cần xuất phải lớn hơn 0.",
                RequestedBaseQty = requiredBaseQty,
                TotalAvailableBase = totalAvailable
            };
        }

        if (totalAvailable < requiredBaseQty)
        {
            return new FefoAllocationResult
            {
                IsSuccess = false,
                ErrorMessage = $"Không đủ tồn kho khả dụng (cần {requiredBaseQty:N0}, hiện còn {totalAvailable:N0}).",
                RequestedBaseQty = requiredBaseQty,
                TotalAvailableBase = totalAvailable
            };
        }

        var slices = new List<FefoBatchSlice>();
        int remaining = requiredBaseQty;

        // Quét nối tiếp từng lô theo thứ tự hạn dùng gần nhất trước cho đến khi đủ số lượng
        foreach (var batch in validBatches)
        {
            if (remaining <= 0) break;

            int take = Math.Min(remaining, batch.QuantityBase);
            slices.Add(new FefoBatchSlice(
                batch.Id,
                batch.BatchNumber,
                batch.ExpiryDate,
                take,
                batch.ImportPricePerBase100,
                batch.Version));

            remaining -= take;
        }

        return new FefoAllocationResult
        {
            IsSuccess = true,
            RequestedBaseQty = requiredBaseQty,
            TotalAvailableBase = totalAvailable,
            Slices = slices
        };
    }

    /// <summary>Tạo chuỗi tóm tắt lô dự kiến hiển thị trên DataGrid giỏ hàng POS</summary>
    public string BuildPreviewText(FefoAllocationResult allocation, string baseUnitName)
    {
        if (!allocation.IsSuccess)
        {
            return $"⚠ {allocation.ErrorMessage}";
        }

        if (allocation.Slices.Count == 1)
        {
            var s = allocation.Slices[0];
            return $"Lô {s.BatchNumber} ({s.QtyBaseAllocated:N0} {baseUnitName} • HSD {s.ExpiryDate})";
        }

        var detail = string.Join(" + ", allocation.Slices.Select(s => $"{s.BatchNumber} ({s.QtyBaseAllocated:N0})"));
        return $"Tách {allocation.Slices.Count} lô: {detail}";
    }
}
