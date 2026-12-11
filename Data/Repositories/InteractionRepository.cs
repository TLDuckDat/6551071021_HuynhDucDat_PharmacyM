using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{
    public class InteractionRepository
    {
        private readonly IDbConnectionFactory _factory;

        public InteractionRepository(IDbConnectionFactory factory) => _factory = factory;

        public async Task<IEnumerable<DrugInteraction>> GetAllAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<DrugInteraction>(
                "SELECT * FROM DrugInteractions ORDER BY Severity DESC, IngredientA ASC;");
        }

        public async Task<int> AddAsync(DrugInteraction rule, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = """
            INSERT INTO DrugInteractions (IngredientA, IngredientB, Severity, WarningMessage)
            VALUES (@IngredientA, @IngredientB, @Severity, @WarningMessage);
            SELECT last_insert_rowid();
            """;

            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, rule, tx);

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, rule);
        }

        /// <summary>Kiểm tra cặp hoạt chất tương tác đã tồn tại (hai chiều A-B hoặc B-A)</summary>
        public async Task<bool> PairExistsAsync(string ingredientA, string ingredientB, DbConnection? existingConn = null, DbTransaction? tx = null)
        {
            const string sql = """
            SELECT COUNT(1) FROM DrugInteractions
            WHERE (LOWER(IngredientA) = LOWER(@A) AND LOWER(IngredientB) = LOWER(@B))
               OR (LOWER(IngredientA) = LOWER(@B) AND LOWER(IngredientB) = LOWER(@A));
            """;
            var param = new { A = ingredientA.Trim(), B = ingredientB.Trim() };
            if (existingConn != null)
                return await existingConn.ExecuteScalarAsync<int>(sql, param, tx) > 0;

            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(sql, param) > 0;
        }

        public async Task DeleteAsync(int id)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("DELETE FROM DrugInteractions WHERE Id = @Id;", new { Id = id });
        }
    }
}