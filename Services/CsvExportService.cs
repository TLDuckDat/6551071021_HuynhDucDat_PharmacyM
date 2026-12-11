using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using PharmacyManagement.DTOs;

namespace PharmacyManagement.Services;

/// <summary>
/// Xuất báo cáo doanh thu, lãi gộp và chi tiết hóa đơn ra tệp CSV chuẩn UTF-8 có BOM để mở trực tiếp trên Microsoft Excel không lỗi tiếng Việt (FR-05.03).
/// </summary>
public class CsvExportService
{
    public async Task ExportFinancialReportAsync(
        string destinationFilePath,
        DateTime fromDate,
        DateTime toDate,
        FinancialReportDto summary,
        IEnumerable<InvoiceExportRowDto> invoiceRows)
    {
        var dir = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        await using var writer = new StreamWriter(destinationFilePath, append: false, encoding: utf8WithBom);

        // Phần 1: Tóm tắt tài chính theo khoảng ngày
        await writer.WriteLineAsync("BÁO CÁO DOANH THU & LỢI NHUẬN GỘP - PHARMACYM");
        await writer.WriteLineAsync($"Khoảng thời gian,{fromDate:dd/MM/yyyy} - {toDate:dd/MM/yyyy}");
        await writer.WriteLineAsync($"Ngày xuất,{DateTime.Now:dd/MM/yyyy HH:mm:ss}");
        await writer.WriteLineAsync($"Tổng số hóa đơn,{summary.InvoiceCount}");
        await writer.WriteLineAsync($"Doanh thu gộp (VNĐ),{summary.GrossRevenue}");
        await writer.WriteLineAsync($"Tiền hoàn trả (VNĐ),{summary.RefundTotal}");
        await writer.WriteLineAsync($"Doanh thu thuần (VNĐ),{summary.NetRevenue}");
        await writer.WriteLineAsync($"Giá vốn hàng bán - COGS (VNĐ),{summary.CostOfGoodsSold}");
        await writer.WriteLineAsync($"Lợi nhuận gộp ròng (VNĐ),{summary.GrossProfit}");
        await writer.WriteLineAsync($"Doanh thu Tiền mặt (VNĐ),{summary.CashRevenue}");
        await writer.WriteLineAsync($"Doanh thu VietQR (VNĐ),{summary.TransferRevenue}");
        await writer.WriteLineAsync($"Doanh thu OTC (VNĐ),{summary.OtcRevenue}");
        await writer.WriteLineAsync($"Doanh thu ETC (VNĐ),{summary.EtcRevenue}");
        await writer.WriteLineAsync();

        // Phần 2: Chi tiết các dòng hóa đơn đã xuất bán
        await writer.WriteLineAsync(string.Join(",",
            "Mã hóa đơn",
            "Thời gian lập",
            "Thu ngân",
            "Khách hàng",
            "Phương thức",
            "Mã thuốc",
            "Tên biệt dược",
            "Phân loại",
            "Số lô xuất",
            "Đơn vị tính",
            "Số lượng bán",
            "SL cơ sở",
            "Thuế VAT (%)",
            "Tiền trước thuế (VNĐ)",
            "Tiền thuế VAT (VNĐ)",
            "Thành tiền (VNĐ)",
            "Giá vốn dòng (VNĐ)"));

        foreach (var row in invoiceRows)
        {
            var paymentLabel = string.Equals(row.PaymentMethod, "Transfer", StringComparison.OrdinalIgnoreCase)
                ? "Chuyển khoản VietQR"
                : "Tiền mặt";

            await writer.WriteLineAsync(string.Join(",",
                Escape(row.InvoiceCode),
                Escape(row.CreatedAt),
                Escape(row.CashierName),
                Escape(row.CustomerName),
                Escape(paymentLabel),
                Escape(row.MedicineCode),
                Escape(row.MedicineName),
                Escape(row.Category),
                Escape(row.BatchNumber),
                Escape(row.UnitName),
                row.QtySold.ToString(),
                row.QtyBaseUnit.ToString(),
                row.VatRate.ToString(),
                row.PreTaxAmount.ToString(),
                row.VatAmount.ToString(),
                row.FinalAmount.ToString(),
                row.LineCogs.ToString()));
        }
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
