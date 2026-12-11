using System.Collections.Generic;

namespace PharmacyManagement.DTOs;

/// <summary>Kết quả nhập dữ liệu hàng loạt từ tệp Excel (.xlsx)</summary>
public sealed class ExcelImportResultDto
{
    public bool IsSuccess { get; init; }
    public int MedicinesAdded { get; set; }
    public int UnitsAdded { get; set; }
    public int BatchesAdded { get; set; }
    public int InteractionsAdded { get; set; }
    public int SkippedCount { get; set; }
    public List<string> Errors { get; init; } = new();

    public string BuildSummaryMessage()
    {
        if (!IsSuccess)
        {
            return Errors.Count > 0
                ? $"Nhập Excel thất bại ({Errors.Count} lỗi): {Errors[0]}"
                : "Nhập Excel thất bại.";
        }

        return $"Nhập Excel thành công: +{MedicinesAdded} thuốc, +{UnitsAdded} ĐVT, +{BatchesAdded} lô hàng, +{InteractionsAdded} luật tương tác" +
               (SkippedCount > 0 ? $" (bỏ qua {SkippedCount} dòng đã tồn tại)." : ".");
    }
}
