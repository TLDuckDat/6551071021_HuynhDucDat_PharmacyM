using Microsoft.Data.Sqlite;
using System;
using System.Data.Common;
using System.IO;
using System.Threading.Tasks;

namespace PharmacyManagement.Data
{
    public class SqliteConnectionFactory : IDbConnectionFactory
    {
        // Các thư mục lưu trữ dữ liệu của ứng dụng
        public string DatabasePath { get; }
        public string PrescriptionsDirectory { get; }
        public string BackupsDirectory { get; }
        public string ExportsDirectory { get; }

        // Chuỗi kết nối SQLite
        private readonly string _connectionString;

        public SqliteConnectionFactory(string? customDbPath = null)
        {
            var baseDir = AppContext.BaseDirectory;
            var dataDir = Path.Combine(baseDir, "Data");

            PrescriptionsDirectory = Path.Combine(dataDir, "Prescriptions");
            BackupsDirectory = Path.Combine(baseDir, "Backups");
            ExportsDirectory = Path.Combine(baseDir, "Exports");

            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(PrescriptionsDirectory);
            Directory.CreateDirectory(BackupsDirectory);
            Directory.CreateDirectory(ExportsDirectory);

            DatabasePath = customDbPath ?? Path.Combine(dataDir, "pharmacym.db");
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared
            }.ToString();
        }

        /// <summary>Dùng cho các tác vụ đặc thù SQLite</summary>
        public async Task<SqliteConnection> CreateSqliteConnectionAsync()
        {
            var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = 
            """
                PRAGMA foreign_keys = ON;
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA busy_timeout = 5000;
            """;
            await cmd.ExecuteNonQueryAsync();

            return connection;
        }
        /// <summary>Triển khai IDbConnectionFactory dùng chung cho toàn bộ Repositories</summary>
        public async Task<DbConnection> CreateConnectionAsync() => await CreateSqliteConnectionAsync();
    }
}
