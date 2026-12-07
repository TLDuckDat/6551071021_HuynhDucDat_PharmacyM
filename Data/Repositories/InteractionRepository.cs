using System.Collections.Generic;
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

        public async Task AddAsync(DrugInteraction rule)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("""
            INSERT INTO DrugInteractions (IngredientA, IngredientB, Severity, WarningMessage)
            VALUES (@IngredientA, @IngredientB, @Severity, @WarningMessage);
            """, rule);
        }

        public async Task DeleteAsync(int id)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync("DELETE FROM DrugInteractions WHERE Id = @Id;", new { Id = id });
        }
    }
}