using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{
    public class InvoiceRepository
    {
        private readonly IDbConnectionFactory _factory;

        public InvoiceRepository(IDbConnectionFactory factory) => _factory = factory;

        private static string EscapeLike(string input) => input.Trim()
            .Replace(@"\", @"\\")
            .Replace("%", @"\%")
            .Replace("_", @"\_");

        /// <summary>Sinh mã hóa đơn tuần tự trong ngày chuẩn HD-yyyyMMdd-XXXX</summary>
        public async Task<string> GenerateNextInvoiceCodeAsync(DbConnection conn, DbTransaction tx, DateTime now)
        {
            var prefix = $"HD-{now:yyyyMMdd}-";
            var lastCode = await conn.ExecuteScalarAsync<string?>(
                "SELECT InvoiceCode FROM Invoices WHERE InvoiceCode LIKE @Prefix ORDER BY Id DESC LIMIT 1;",
                new { Prefix = prefix + "%" }, tx);

            int nextSeq = 1;
            if (!string.IsNullOrWhiteSpace(lastCode) && lastCode.Length > prefix.Length)
            {
                var suffix = lastCode[prefix.Length..];
                if (int.TryParse(suffix, out var parsed))
                {
                    nextSeq = parsed + 1;
                }
            }

            return $"{prefix}{nextSeq:D4}";
        }

        public async Task<int> InsertInvoiceWithItemsAsync(DbConnection conn, DbTransaction tx, Invoice invoice, IEnumerable<InvoiceItem> items)
        {
            var invoiceId = await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Invoices (InvoiceCode, ShiftId, CashierId, CreatedAt, CustomerName, PaymentMethod, CashReceived, DoctorName, PrescriptionImagePath, TotalPreTax, TotalVat, TotalAmount)
            VALUES (@InvoiceCode, @ShiftId, @CashierId, @CreatedAt, @CustomerName, @PaymentMethod, @CashReceived, @DoctorName, @PrescriptionImagePath, @TotalPreTax, @TotalVat, @TotalAmount);
            SELECT last_insert_rowid();
            """, invoice, tx);

            foreach (var item in items)
            {
                item.InvoiceId = invoiceId;
                await conn.ExecuteAsync("""
                INSERT INTO InvoiceItems (InvoiceId, BatchId, UnitId, QtySold, QtyBaseUnit, VatRate, PreTaxAmount, VatAmount, FinalAmount, UnitCostBase100)
                VALUES (@InvoiceId, @BatchId, @UnitId, @QtySold, @QtyBaseUnit, @VatRate, @PreTaxAmount, @VatAmount, @FinalAmount, @UnitCostBase100);
                """, item, tx);
            }

            return invoiceId;
        }

        public async Task<Invoice?> GetByIdAsync(int invoiceId, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT * FROM Invoices WHERE Id = @Id;";
            if (existingConn != null)
                return await existingConn.QueryFirstOrDefaultAsync<Invoice>(sql, new { Id = invoiceId }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<Invoice>(sql, new { Id = invoiceId });
        }

        public async Task<IEnumerable<Invoice>> GetByDateRangeAsync(string fromIso, string toIso, string? searchCodeOrCustomer = null)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var parameters = new DynamicParameters();
            parameters.Add("From", fromIso);
            parameters.Add("To", toIso);

            var sql = "SELECT * FROM Invoices WHERE CreatedAt >= @From AND CreatedAt <= @To";
            if (!string.IsNullOrWhiteSpace(searchCodeOrCustomer))
            {
                sql += @" AND (InvoiceCode LIKE @Kw ESCAPE '\' OR CustomerName LIKE @Kw ESCAPE '\')";
                parameters.Add("Kw", $"%{EscapeLike(searchCodeOrCustomer)}%");
            }

            sql += " ORDER BY CreatedAt DESC;";
            return await conn.QueryAsync<Invoice>(sql, parameters);
        }

        public async Task<IEnumerable<InvoiceItem>> GetItemsByInvoiceIdAsync(int invoiceId, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT * FROM InvoiceItems WHERE InvoiceId = @InvoiceId ORDER BY Id ASC;";
            if (existingConn != null)
                return await existingConn.QueryAsync<InvoiceItem>(sql, new { InvoiceId = invoiceId }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<InvoiceItem>(sql, new { InvoiceId = invoiceId });
        }

        /// <summary>Thống kê nhanh doanh thu và số lượng hóa đơn trong ngày cho Dashboard (FR-01.01)</summary>
        public async Task<TodayKpiDto> GetTodayKpiAsync(DateTime date)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var fromIso = date.Date.ToString("yyyy-MM-ddT00:00:00");
            var toIso = date.Date.ToString("yyyy-MM-ddT23:59:59");

            var kpi = await conn.QuerySingleAsync<TodayKpiDto>("""
            SELECT
                COALESCE(SUM(TotalAmount), 0) AS GrossRevenue,
                COUNT(1) AS InvoiceCount,
                COALESCE(SUM(CASE WHEN PaymentMethod = 'Cash' THEN 1 ELSE 0 END), 0) AS CashInvoiceCount,
                COALESCE(SUM(CASE WHEN PaymentMethod = 'Transfer' THEN 1 ELSE 0 END), 0) AS TransferInvoiceCount
            FROM Invoices
            WHERE CreatedAt >= @From AND CreatedAt <= @To;
            """, new { From = fromIso, To = toIso });

            kpi.RefundTotal = await conn.ExecuteScalarAsync<long>(
                "SELECT COALESCE(SUM(RefundAmount), 0) FROM SalesReturns WHERE CreatedAt >= @From AND CreatedAt <= @To;",
                new { From = fromIso, To = toIso });

            return kpi;
        }

        /// <summary>Danh sách hóa đơn kèm trạng thái hoàn trả cho màn hình Lịch sử & Đổi trả (FR-04.01)</summary>
        public async Task<IEnumerable<InvoiceHistoryDto>> GetInvoiceHistoryWithReturnStatusAsync(
            string? fromIso = null,
            string? toIso = null,
            string? keyword = null)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var parameters = new DynamicParameters();
            var sql = """
            SELECT
                i.Id,
                i.InvoiceCode,
                i.ShiftId,
                i.CashierId,
                u.FullName AS CashierName,
                i.CreatedAt,
                i.CustomerName,
                i.DoctorName,
                i.PrescriptionImagePath,
                i.PaymentMethod,
                i.CashReceived,
                i.TotalPreTax,
                i.TotalVat,
                i.TotalAmount,
                COALESCE((SELECT SUM(sr.RefundAmount) FROM SalesReturns sr WHERE sr.OriginalInvoiceId = i.Id), 0) AS TotalRefundedAmount,
                COALESCE((SELECT SUM(ii.QtyBaseUnit) FROM InvoiceItems ii WHERE ii.InvoiceId = i.Id), 0) AS TotalBaseQtySold,
                COALESCE((
                    SELECT SUM(sri.QtyBaseReturned)
                    FROM SalesReturnItems sri
                    INNER JOIN InvoiceItems ii ON ii.Id = sri.OriginalInvoiceItemId
                    WHERE ii.InvoiceId = i.Id
                ), 0) AS TotalBaseQtyReturned
            FROM Invoices i
            INNER JOIN Users u ON u.Id = i.CashierId
            WHERE 1 = 1
            """;

            if (!string.IsNullOrWhiteSpace(fromIso))
            {
                sql += " AND i.CreatedAt >= @From";
                parameters.Add("From", fromIso);
            }

            if (!string.IsNullOrWhiteSpace(toIso))
            {
                sql += " AND i.CreatedAt <= @To";
                parameters.Add("To", toIso);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += @" AND (i.InvoiceCode LIKE @Kw ESCAPE '\' OR COALESCE(i.CustomerName, '') LIKE @Kw ESCAPE '\')";
                parameters.Add("Kw", $"%{EscapeLike(keyword)}%");
            }

            sql += " ORDER BY i.CreatedAt DESC, i.Id DESC LIMIT 200;";
            return await conn.QueryAsync<InvoiceHistoryDto>(sql, parameters);
        }

        /// <summary>Chi tiết các dòng hóa đơn kèm thông tin lô gốc và số lượng cơ sở đã trả trước đó</summary>
        public async Task<IEnumerable<InvoiceDetailLineDto>> GetDetailedInvoiceLinesAsync(int invoiceId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<InvoiceDetailLineDto>("""
            SELECT
                ii.Id AS InvoiceItemId,
                ii.InvoiceId,
                ii.BatchId,
                b.BatchNumber,
                b.ExpiryDate,
                m.Id AS MedicineId,
                m.Code AS MedicineCode,
                m.Name AS MedicineName,
                m.BaseUnitName,
                ii.UnitId,
                mu.UnitName,
                mu.ConversionRate,
                ii.QtySold,
                ii.QtyBaseUnit,
                COALESCE((SELECT SUM(sri.QtyBaseReturned) FROM SalesReturnItems sri WHERE sri.OriginalInvoiceItemId = ii.Id), 0) AS QtyBaseAlreadyReturned,
                ii.VatRate,
                ii.PreTaxAmount,
                ii.VatAmount,
                ii.FinalAmount,
                ii.UnitCostBase100
            FROM InvoiceItems ii
            INNER JOIN MedicineBatches b ON b.Id = ii.BatchId
            INNER JOIN Medicines m ON m.Id = b.MedicineId
            INNER JOIN MedicineUnits mu ON mu.Id = ii.UnitId
            WHERE ii.InvoiceId = @InvoiceId
            ORDER BY ii.Id ASC;
            """, new { InvoiceId = invoiceId });
        }

        /// <summary>Tổng hợp báo cáo doanh thu, giá vốn theo lô bán, hoàn trả, phân tích kênh và Top 10 sản phẩm (FR-05.01, FR-05.02)</summary>
        public async Task<FinancialReportDto> GetFinancialSummaryAsync(string fromIso, string toIso)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var range = new { From = fromIso, To = toIso };

            var report = await conn.QuerySingleAsync<FinancialReportDto>("""
            SELECT
                COALESCE(SUM(TotalAmount), 0) AS GrossRevenue,
                COUNT(1) AS InvoiceCount,
                COALESCE(SUM(CASE WHEN PaymentMethod = 'Cash' THEN TotalAmount ELSE 0 END), 0) AS CashRevenue,
                COALESCE(SUM(CASE WHEN PaymentMethod = 'Transfer' THEN TotalAmount ELSE 0 END), 0) AS TransferRevenue
            FROM Invoices
            WHERE CreatedAt >= @From AND CreatedAt <= @To;
            """, range);

            report.RefundTotal = await conn.ExecuteScalarAsync<long>(
                "SELECT COALESCE(SUM(RefundAmount), 0) FROM SalesReturns WHERE CreatedAt >= @From AND CreatedAt <= @To;",
                range);

            // Tính tổng giá vốn theo UnitCostBase100 chụp lúc bán (trừ phần hàng nguyên vẹn đã hoàn kho trong kỳ)
            var cogsRow = await conn.QuerySingleAsync<(long GrossCogs, long RestoredCogs, long OtcRevenue, long EtcRevenue)>("""
            SELECT
                CAST(ROUND(COALESCE(SUM(ii.QtyBaseUnit * ii.UnitCostBase100), 0) / 100.0) AS INTEGER) AS GrossCogs,
                COALESCE((
                    SELECT CAST(ROUND(COALESCE(SUM(sri.QtyBaseReturned * ii2.UnitCostBase100), 0) / 100.0) AS INTEGER)
                    FROM SalesReturnItems sri
                    INNER JOIN SalesReturns sr ON sr.Id = sri.ReturnId
                    INNER JOIN InvoiceItems ii2 ON ii2.Id = sri.OriginalInvoiceItemId
                    WHERE sri.RestoreToStock = 1 AND sr.CreatedAt >= @From AND sr.CreatedAt <= @To
                ), 0) AS RestoredCogs,
                COALESCE(SUM(CASE WHEN m.Category = 'OTC' THEN ii.FinalAmount ELSE 0 END), 0) AS OtcRevenue,
                COALESCE(SUM(CASE WHEN m.Category = 'ETC' THEN ii.FinalAmount ELSE 0 END), 0) AS EtcRevenue
            FROM InvoiceItems ii
            INNER JOIN Invoices i ON i.Id = ii.InvoiceId
            INNER JOIN MedicineBatches b ON b.Id = ii.BatchId
            INNER JOIN Medicines m ON m.Id = b.MedicineId
            WHERE i.CreatedAt >= @From AND i.CreatedAt <= @To;
            """, range);

            report.CostOfGoodsSold = Math.Max(0, cogsRow.GrossCogs - cogsRow.RestoredCogs);
            report.OtcRevenue = cogsRow.OtcRevenue;
            report.EtcRevenue = cogsRow.EtcRevenue;

            // Top 10 thuốc đóng góp lãi gộp cao nhất trong khoảng thời gian
            var topItems = await conn.QueryAsync<TopMedicineProfitDto>("""
            SELECT
                m.Id AS MedicineId,
                m.Code AS MedicineCode,
                m.Name AS MedicineName,
                m.Category,
                m.BaseUnitName,
                COALESCE(SUM(ii.QtyBaseUnit), 0) AS TotalBaseSold,
                COALESCE(SUM(ii.FinalAmount), 0) AS GrossRevenue,
                CAST(ROUND(COALESCE(SUM(ii.QtyBaseUnit * ii.UnitCostBase100), 0) / 100.0) AS INTEGER) AS CostOfGoodsSold,
                COALESCE((
                    SELECT SUM(sri.RefundLineAmount)
                    FROM SalesReturnItems sri
                    INNER JOIN SalesReturns sr ON sr.Id = sri.ReturnId
                    INNER JOIN InvoiceItems ii2 ON ii2.Id = sri.OriginalInvoiceItemId
                    INNER JOIN MedicineBatches b2 ON b2.Id = ii2.BatchId
                    WHERE b2.MedicineId = m.Id AND sr.CreatedAt >= @From AND sr.CreatedAt <= @To
                ), 0) AS RefundAmount
            FROM InvoiceItems ii
            INNER JOIN Invoices i ON i.Id = ii.InvoiceId
            INNER JOIN MedicineBatches b ON b.Id = ii.BatchId
            INNER JOIN Medicines m ON m.Id = b.MedicineId
            WHERE i.CreatedAt >= @From AND i.CreatedAt <= @To
            GROUP BY m.Id, m.Code, m.Name, m.Category, m.BaseUnitName
            ORDER BY (GrossRevenue - RefundAmount - CostOfGoodsSold) DESC, GrossRevenue DESC
            LIMIT 10;
            """, range);

            report.TopMedicines = topItems.ToList();
            return report;
        }

        /// <summary>Truy vấn chi tiết hóa đơn để xuất báo cáo CSV chuẩn UTF-8 BOM (FR-05.03)</summary>
        public async Task<IEnumerable<InvoiceExportRowDto>> GetInvoiceExportRowsAsync(string fromIso, string toIso)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<InvoiceExportRowDto>("""
            SELECT
                i.InvoiceCode,
                i.CreatedAt,
                u.FullName AS CashierName,
                COALESCE(i.CustomerName, 'Khách mua lẻ') AS CustomerName,
                i.PaymentMethod,
                m.Code AS MedicineCode,
                m.Name AS MedicineName,
                m.Category,
                b.BatchNumber,
                mu.UnitName,
                ii.QtySold,
                ii.QtyBaseUnit,
                ii.VatRate,
                ii.PreTaxAmount,
                ii.VatAmount,
                ii.FinalAmount,
                CAST(ROUND((ii.QtyBaseUnit * ii.UnitCostBase100) / 100.0) AS INTEGER) AS LineCogs
            FROM InvoiceItems ii
            INNER JOIN Invoices i ON i.Id = ii.InvoiceId
            INNER JOIN Users u ON u.Id = i.CashierId
            INNER JOIN MedicineBatches b ON b.Id = ii.BatchId
            INNER JOIN Medicines m ON m.Id = b.MedicineId
            INNER JOIN MedicineUnits mu ON mu.Id = ii.UnitId
            WHERE i.CreatedAt >= @From AND i.CreatedAt <= @To
            ORDER BY i.CreatedAt DESC, i.Id DESC, ii.Id ASC;
            """, new { From = fromIso, To = toIso });
        }
    }
}