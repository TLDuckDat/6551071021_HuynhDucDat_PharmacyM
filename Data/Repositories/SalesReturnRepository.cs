using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{
    public class SalesReturnRepository
    {
        private readonly IDbConnectionFactory _factory;

        public SalesReturnRepository(IDbConnectionFactory factory) => _factory = factory;

        /// <summary>Tính tổng số lượng cơ sở đã hoàn trả lũy kế cho 1 dòng hóa đơn gốc (BR-09)</summary>
        public async Task<int> GetTotalReturnedBaseQtyAsync(int originalInvoiceItemId, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT COALESCE(SUM(QtyBaseReturned), 0) FROM SalesReturnItems WHERE OriginalInvoiceItemId = @ItemId;";
            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, new { ItemId = originalInvoiceItemId }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, new { ItemId = originalInvoiceItemId });
        }

        public async Task<int> InsertReturnWithItemsAsync(DbConnection conn, DbTransaction tx, SalesReturn salesReturn, IEnumerable<SalesReturnItem> items)
        {
            var returnId = await conn.ExecuteScalarAsync<int>("""
            INSERT INTO SalesReturns (OriginalInvoiceId, ShiftId, ApprovedBy, CreatedAt, Reason, RefundMethod, RefundAmount)
            VALUES (@OriginalInvoiceId, @ShiftId, @ApprovedBy, @CreatedAt, @Reason, @RefundMethod, @RefundAmount);
            SELECT last_insert_rowid();
            """, salesReturn, tx);

            foreach (var item in items)
            {
                item.ReturnId = returnId;
                await conn.ExecuteAsync("""
                INSERT INTO SalesReturnItems (ReturnId, OriginalInvoiceItemId, BatchId, RestoreToStock, QtyBaseReturned, RefundLineAmount)
                VALUES (@ReturnId, @OriginalInvoiceItemId, @BatchId, @RestoreToStock, @QtyBaseReturned, @RefundLineAmount);
                """, item, tx);
            }

            return returnId;
        }

        public async Task<long> GetTotalRefundAmountByDateRangeAsync(string fromIso, string toIso)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<long>(
                "SELECT COALESCE(SUM(RefundAmount), 0) FROM SalesReturns WHERE CreatedAt >= @From AND CreatedAt <= @To;",
                new { From = fromIso, To = toIso });
        }
    }
}
