using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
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

        public async Task<IEnumerable<InvoiceItem>> GetItemsByInvoiceIdAsync(int invoiceId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<InvoiceItem>(
                "SELECT * FROM InvoiceItems WHERE InvoiceId = @InvoiceId ORDER BY Id ASC;",
                new { InvoiceId = invoiceId });
        }
    }
}