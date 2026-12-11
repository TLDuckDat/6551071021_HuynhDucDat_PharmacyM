using System.Collections.Generic;
using System.Linq;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Định dạng hiển thị tồn kho dạng phân rã đóng gói từ lớn đến nhỏ theo đơn vị cơ sở (BR-01).
/// Ví dụ: 342 Viên (1 Hộp = 100, 1 Vỉ = 10) -> "3 Hộp, 4 Vỉ, 2 Viên".
/// </summary>
public class StockDisplayFormatter
{
    public string Format(int totalBaseQty, string baseUnitName, IEnumerable<MedicineUnit>? units)
    {
        var safeBaseUnit = string.IsNullOrWhiteSpace(baseUnitName) ? "Đơn vị" : baseUnitName.Trim();
        if (totalBaseQty <= 0)
        {
            return $"0 {safeBaseUnit}";
        }

        // Sắp xếp các đơn vị quy đổi theo hệ số giảm dần để chia nguyên liên tiếp
        var orderedUnits = (units ?? Enumerable.Empty<MedicineUnit>())
            .Where(u => u.ConversionRate >= 1 && !string.IsNullOrWhiteSpace(u.UnitName))
            .GroupBy(u => u.ConversionRate)
            .Select(g => g.OrderByDescending(x => x.IsBaseUnit).First())
            .OrderByDescending(u => u.ConversionRate)
            .ToList();

        if (orderedUnits.Count == 0)
        {
            return $"{totalBaseQty:N0} {safeBaseUnit}";
        }

        var parts = new List<string>();
        int remaining = totalBaseQty;

        foreach (var unit in orderedUnits)
        {
            if (remaining < unit.ConversionRate) continue;

            int count = remaining / unit.ConversionRate;
            remaining %= unit.ConversionRate;
            if (count > 0)
            {
                parts.Add($"{count:N0} {unit.UnitName.Trim()}");
            }
        }

        // Nếu vẫn còn phần lẻ chưa rơi vào đơn vị cơ sở (VD chưa khai báo unit rate = 1)
        if (remaining > 0)
        {
            parts.Add($"{remaining:N0} {safeBaseUnit}");
        }

        return parts.Count > 0 ? string.Join(", ", parts) : $"0 {safeBaseUnit}";
    }
}
