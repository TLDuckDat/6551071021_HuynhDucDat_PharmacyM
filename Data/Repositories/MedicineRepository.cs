using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{

    public class MedicineRepository
    {
        private readonly IDbConnectionFactory _factory;

        public MedicineRepository(IDbConnectionFactory factory) => _factory = factory;

        private static string EscapeLike(string input) => input.Trim()
            .Replace(@"\", @"\\")
            .Replace("%", @"\%")
            .Replace("_", @"\_");

        public async Task<IEnumerable<Medicine>> SearchAsync(string? keyword = null, string? category = null)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var parameters = new DynamicParameters();
            var sql = "SELECT * FROM Medicines WHERE IsActive = 1";

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += @" AND (Name LIKE @Kw ESCAPE '\' OR Code LIKE @Kw ESCAPE '\' OR ActiveIngredient LIKE @Kw ESCAPE '\')";
                parameters.Add("Kw", $"%{EscapeLike(keyword)}%");
            }

            if (!string.IsNullOrWhiteSpace(category) && category != "All")
            {
                sql += " AND Category = @Category";
                parameters.Add("Category", category);
            }

            sql += " ORDER BY Name ASC;";
            return await conn.QueryAsync<Medicine>(sql, parameters);
        }

        public async Task<Medicine?> GetByIdAsync(int id, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT * FROM Medicines WHERE Id = @Id;";
            if (existingConn != null)
                return await existingConn.QueryFirstOrDefaultAsync<Medicine>(sql, new { Id = id }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<Medicine>(sql, new { Id = id });
        }

        public async Task<Medicine?> GetByCodeAsync(string code, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT * FROM Medicines WHERE LOWER(Code) = LOWER(@Code) LIMIT 1;";
            var param = new { Code = code.Trim() };
            if (existingConn != null)
                return await existingConn.QueryFirstOrDefaultAsync<Medicine>(sql, param, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<Medicine>(sql, param);
        }

        public async Task<Medicine?> GetByBarcodeAsync(string barcode)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<Medicine>("""
            SELECT m.* FROM Medicines m
            INNER JOIN MedicineUnits u ON m.Id = u.MedicineId
            WHERE u.Barcode = @Barcode AND m.IsActive = 1;
            """, new { Barcode = barcode.Trim() });
        }

        /// <summary>Tìm cả thông tin thuốc và đơn vị tính tương ứng với mã vạch vừa quét</summary>
        public async Task<(Medicine Medicine, MedicineUnit Unit)?> GetUnitWithMedicineByBarcodeAsync(string barcode)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var unit = await conn.QueryFirstOrDefaultAsync<MedicineUnit>("""
            SELECT u.* FROM MedicineUnits u
            INNER JOIN Medicines m ON m.Id = u.MedicineId
            WHERE u.Barcode = @Barcode AND m.IsActive = 1
            LIMIT 1;
            """, new { Barcode = barcode.Trim() });

            if (unit is null) return null;

            var med = await conn.QueryFirstOrDefaultAsync<Medicine>(
                "SELECT * FROM Medicines WHERE Id = @Id AND IsActive = 1;",
                new { Id = unit.MedicineId });

            return med is null ? null : (med, unit);
        }

        public async Task<IEnumerable<MedicineUnit>> GetAllUnitsAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<MedicineUnit>(
                "SELECT * FROM MedicineUnits ORDER BY MedicineId ASC, ConversionRate ASC;");
        }

        public async Task<IEnumerable<MedicineBatch>> GetAllBatchesAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<MedicineBatch>(
                "SELECT * FROM MedicineBatches ORDER BY MedicineId ASC, ExpiryDate ASC, Id ASC;");
        }

        public async Task<MedicineBatch?> GetBatchByIdAsync(int batchId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<MedicineBatch>(
                "SELECT * FROM MedicineBatches WHERE Id = @Id;",
                new { Id = batchId });
        }

        public async Task<int> InsertMedicineAsync(Medicine med, IEnumerable<MedicineUnit> units)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                var medId = await InsertMedicineInTransactionAsync(conn, tx, med, units);
                await tx.CommitAsync();
                return medId;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<int> InsertMedicineInTransactionAsync(DbConnection conn, DbTransaction tx, Medicine med, IEnumerable<MedicineUnit> units)
        {
            var medId = await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Medicines (Code, Name, ActiveIngredient, Category, VatRate, BaseUnitName, MinStockBase, IsActive)
            VALUES (@Code, @Name, @ActiveIngredient, @Category, @VatRate, @BaseUnitName, @MinStockBase, 1);
            SELECT last_insert_rowid();
            """, med, tx);

            foreach (var u in units)
            {
                u.MedicineId = medId;
                await conn.ExecuteAsync("""
                INSERT INTO MedicineUnits (MedicineId, UnitName, ConversionRate, Barcode, SalePrice, IsBaseUnit)
                VALUES (@MedicineId, @UnitName, @ConversionRate, @Barcode, @SalePrice, @IsBaseUnit);
                """, u, tx);
            }

            return medId;
        }

        public async Task UpdateMedicineAsync(Medicine med)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("""
            UPDATE Medicines
            SET Code = @Code, Name = @Name, ActiveIngredient = @ActiveIngredient,
                Category = @Category, VatRate = @VatRate, BaseUnitName = @BaseUnitName,
                MinStockBase = @MinStockBase, IsActive = @IsActive
            WHERE Id = @Id;
            """, med);
        }

        /// <summary>Ẩn mềm thuốc (IsActive = 0) để bảo toàn lịch sử hóa đơn và lô thuốc</summary>
        public async Task SoftDeleteMedicineAsync(int medicineId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync(
                "UPDATE Medicines SET IsActive = 0 WHERE Id = @Id;",
                new { Id = medicineId });
        }

        public async Task<IEnumerable<MedicineUnit>> GetUnitsByMedicineIdAsync(int medicineId, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT * FROM MedicineUnits WHERE MedicineId = @MedicineId ORDER BY ConversionRate ASC;";
            if (existingConn != null)
                return await existingConn.QueryAsync<MedicineUnit>(sql, new { MedicineId = medicineId }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<MedicineUnit>(sql, new { MedicineId = medicineId });
        }

        public async Task<int> AddUnitAsync(MedicineUnit unit, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = """
            INSERT INTO MedicineUnits (MedicineId, UnitName, ConversionRate, Barcode, SalePrice, IsBaseUnit)
            VALUES (@MedicineId, @UnitName, @ConversionRate, @Barcode, @SalePrice, @IsBaseUnit);
            SELECT last_insert_rowid();
            """;
            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, unit, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, unit);
        }

        public async Task UpdateUnitAsync(MedicineUnit unit)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("""
            UPDATE MedicineUnits
            SET UnitName = @UnitName, ConversionRate = @ConversionRate, Barcode = @Barcode, SalePrice = @SalePrice
            WHERE Id = @Id;
            """, unit);
        }

        public async Task<bool> DeleteUnitAsync(int unitId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var affected = await conn.ExecuteAsync(
                "DELETE FROM MedicineUnits WHERE Id = @Id AND IsBaseUnit = 0;",
                new { Id = unitId });
            return affected > 0;
        }

        public async Task<IEnumerable<MedicineBatch>> GetBatchesByMedicineIdAsync(int medicineId)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<MedicineBatch>(
                "SELECT * FROM MedicineBatches WHERE MedicineId = @MedicineId ORDER BY ExpiryDate ASC, Id ASC;",
                new { MedicineId = medicineId });
        }

        /// <summary>Truy vấn các lô khả dụng sắp xếp theo FEFO (BR-02, BR-03)</summary>
        public async Task<IEnumerable<MedicineBatch>> GetAvailableFefoBatchesAsync(int medicineId, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            const string sql = """
            SELECT * FROM MedicineBatches
            WHERE MedicineId = @MedicineId
              AND Status = 'Active'
              AND ExpiryDate > @Today
              AND QuantityBase > 0
            ORDER BY ExpiryDate ASC, Id ASC;
            """;

            if (existingConn != null)
                return await existingConn.QueryAsync<MedicineBatch>(sql, new { MedicineId = medicineId, Today = today }, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<MedicineBatch>(sql, new { MedicineId = medicineId, Today = today });
        }

        public async Task<int> InsertBatchAsync(MedicineBatch batch, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = """
            INSERT INTO MedicineBatches (MedicineId, BatchNumber, ExpiryDate, ImportPricePerBase100, QuantityBase, Status, SupplierName, ImportedAt, Version)
            VALUES (@MedicineId, @BatchNumber, @ExpiryDate, @ImportPricePerBase100, @QuantityBase, @Status, @SupplierName, @ImportedAt, 1);
            SELECT last_insert_rowid();
            """;

            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, batch, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, batch);
        }

        public async Task<bool> BatchExistsAsync(int medicineId, string batchNumber, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = "SELECT COUNT(1) FROM MedicineBatches WHERE MedicineId = @MedicineId AND LOWER(BatchNumber) = LOWER(@BatchNumber);";
            var param = new { MedicineId = medicineId, BatchNumber = batchNumber.Trim() };
            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, param, tx) > 0;

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, param) > 0;
        }

        /// <summary>Trừ tồn kho lô với Optimistic Lock chống âm kho (BR-08)</summary>
        public async Task<bool> DeductBatchStockAsync(DbConnection conn, DbTransaction tx, int batchId, int qtyBaseToDeduct, int expectedVersion)
        {
            var affected = await conn.ExecuteAsync("""
            UPDATE MedicineBatches
            SET QuantityBase = QuantityBase - @Qty,
                Version = Version + 1
            WHERE Id = @BatchId
              AND Status = 'Active'
              AND QuantityBase >= @Qty
              AND Version = @Version;
            """,
                new { Qty = qtyBaseToDeduct, BatchId = batchId, Version = expectedVersion }, tx);

            return affected == 1;
        }

        /// <summary>Cộng hoàn tồn kho về đúng lô gốc khi đổi trả (BR-09)</summary>
        public async Task RestoreBatchStockAsync(DbConnection conn, DbTransaction tx, int batchId, int qtyBaseReturned)
        {
            await conn.ExecuteAsync("""
            UPDATE MedicineBatches
            SET QuantityBase = QuantityBase + @Qty,
                Version = Version + 1
            WHERE Id = @BatchId;
            """,
                new { Qty = qtyBaseReturned, BatchId = batchId }, tx);
        }

        public async Task UpdateBatchStatusAsync(int batchId, string newStatus)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync(
                "UPDATE MedicineBatches SET Status = @Status, Version = Version + 1 WHERE Id = @Id;",
                new { Status = newStatus, Id = batchId });
        }

        /// <summary>Lấy danh sách lô sắp hết hạn trong vòng N ngày hoặc đã hết hạn cho Dashboard</summary>
        public async Task<IEnumerable<(MedicineBatch Batch, string MedicineName, string BaseUnitName)>> GetExpiringBatchesAsync(int withinDays = 180)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var thresholdDate = DateTime.Today.AddDays(withinDays).ToString("yyyy-MM-dd");
            var rows = await conn.QueryAsync<ExpiringBatchRow>("""
            SELECT b.*, m.Name AS MedicineName, m.BaseUnitName
            FROM MedicineBatches b
            INNER JOIN Medicines m ON b.MedicineId = m.Id
            WHERE b.QuantityBase > 0
              AND b.Status IN ('Active', 'Expired')
              AND b.ExpiryDate <= @Threshold
            ORDER BY b.ExpiryDate ASC;
            """, new { Threshold = thresholdDate });

            return rows.Select(r => ((MedicineBatch)r, r.MedicineName, r.BaseUnitName));
        }

        /// <summary>Lấy danh sách thuốc có tổng tồn khả dụng <= MinStockBase</summary>
        public async Task<IEnumerable<(Medicine Med, int AvailableBaseQty)>> GetLowStockMedicinesAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            var rows = await conn.QueryAsync<LowStockMedicineRow>("""
            SELECT m.*,
                   COALESCE(SUM(CASE WHEN b.Status = 'Active' AND b.ExpiryDate > @Today THEN b.QuantityBase ELSE 0 END), 0) AS AvailableQty
            FROM Medicines m
            LEFT JOIN MedicineBatches b ON m.Id = b.MedicineId
            WHERE m.IsActive = 1
            GROUP BY m.Id
            HAVING AvailableQty <= m.MinStockBase
            ORDER BY AvailableQty ASC;
            """, new { Today = today });

            return rows.Select(r => ((Medicine)r, r.AvailableQty));
        }

        private sealed class ExpiringBatchRow : MedicineBatch
        {
            public string MedicineName { get; set; } = string.Empty;
            public string BaseUnitName { get; set; } = string.Empty;
        }

        private sealed class LowStockMedicineRow : Medicine
        {
            public int AvailableQty { get; set; }
        }
    }
}