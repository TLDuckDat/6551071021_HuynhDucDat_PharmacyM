using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using PharmacyManagement.Data;
using PharmacyManagement.Models;

namespace PharmacyManagement.Data.Repositories
{
    public class UserRepository
    {
        private readonly IDbConnectionFactory _factory;
        public UserRepository(IDbConnectionFactory factory) => _factory = factory;

        public async Task<User?> GetByUsernameAsync(string username)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE LOWER(Username) = @Username AND IsActive = 1;",
                new { Username = username.Trim().ToLowerInvariant() });
        }

        public async Task<IEnumerable<User>> GetAllAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<User>("SELECT * FROM Users ORDER BY Id ASC;");
        }

        public async Task<IEnumerable<User>> GetActiveAdminsAsync()
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.QueryAsync<User>(
                "SELECT * FROM Users WHERE Role = 'Admin' AND IsActive = 1 ORDER BY Id ASC;");
        }

        public async Task<int> AddAsync(User user)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO Users (Username, PasswordHash, FullName, Role, IsActive)
            VALUES (@Username, @PasswordHash, @FullName, @Role, @IsActive);
            SELECT last_insert_rowid();
            """, user);
        }

        public async Task UpdateStatusAsync(int userId, bool isActive)
        {
            await using var conn = await _factory.CreateConnectionAsync();
            await conn.ExecuteAsync(
                "UPDATE Users SET IsActive = @IsActive WHERE Id = @Id;",
                new { Id = userId, IsActive = isActive });
        }
    }
}