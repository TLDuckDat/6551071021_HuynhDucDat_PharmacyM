using Dapper;
using PharmacyManagement.Models;
using System.Data.Common;
using System.Threading.Tasks;

namespace PharmacyManagement.Data
{
    public static class SeedData
    {
        public static async Task SeedAsync(DbConnection conn)
        {
            var userCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM Users;");
            if (userCount > 0) return;

            var admin = new User
            {
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                FullName = "Quản trị viên",
                Role = "Admin",
                IsActive = true
            };

            await conn.ExecuteAsync(
                """
                INSERT INTO Users (Username, PasswordHash, FullName, Role, IsActive)
                VALUES (@Username, @PasswordHash, @FullName, @Role, @IsActive);
                """, admin);
        }
    }
}

