using System;
using System.Data.Common;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{
    public class CashShiftRepository
    {
        private readonly IDbConnectionFactory _factory;

        public CashShiftRepository(IDbConnectionFactory factory) => _factory = factory;

        public async Task<CashShift?> GetOpenShiftAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<CashShift>(
                "SELECT * FROM CashShifts WHERE Status = 'Open' ORDER BY Id DESC LIMIT 1;");
        }

        public async Task<int> OpenShiftAsync(int cashierId, long openingCash)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>("""
            INSERT INTO CashShifts (CashierId, OpenedAt, OpeningCash, Status)
            VALUES (@CashierId, @OpenedAt, @OpeningCash, 'Open');
            SELECT last_insert_rowid();
            """,
                new
                {
                    CashierId = cashierId,
                    OpenedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                    OpeningCash = openingCash
                });
        }

        public async Task AddSaleRevenueAsync(DbConnection conn, DbTransaction tx, int shiftId, string paymentMethod, long amount)
        {
            var column = paymentMethod == "Transfer" ? "SystemTransfer" : "SystemCash";
            await conn.ExecuteAsync(
                $"UPDATE CashShifts SET {column} = {column} + @Amount WHERE Id = @ShiftId AND Status = 'Open';",
                new { Amount = amount, ShiftId = shiftId }, tx);
        }

        public async Task AddCashRefundAsync(DbConnection conn, DbTransaction tx, int shiftId, long refundAmount)
        {
            await conn.ExecuteAsync(
                "UPDATE CashShifts SET CashRefundTotal = CashRefundTotal + @Amount WHERE Id = @ShiftId AND Status = 'Open';",
                new { Amount = refundAmount, ShiftId = shiftId }, tx);
        }

        public async Task CloseShiftAsync(int shiftId, long actualCash, long discrepancy, string? note)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("""
            UPDATE CashShifts
            SET ClosedAt = @ClosedAt,
                ActualCash = @ActualCash,
                Discrepancy = @Discrepancy,
                Note = @Note,
                Status = 'Closed'
            WHERE Id = @ShiftId AND Status = 'Open';
            """,
                new
                {
                    ShiftId = shiftId,
                    ClosedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                    ActualCash = actualCash,
                    Discrepancy = discrepancy,
                    Note = note
                });
        }
    }
}