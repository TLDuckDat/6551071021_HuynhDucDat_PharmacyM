using System;
using System.IO;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;
using PharmacyManagement.Data;

namespace PharmacyManagement.Services;

/// <summary>
/// Sao lưu nóng và khôi phục an toàn CSDL SQLite chế độ WAL (FR-01.05, UC-04 bước g).
/// </summary>
public class BackupService
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly DatabaseInitializer _databaseInitializer;

    public BackupService(SqliteConnectionFactory connectionFactory, DatabaseInitializer databaseInitializer)
    {
        _connectionFactory = connectionFactory;
        _databaseInitializer = databaseInitializer;
    }

    /// <summary>
    /// Sao lưu nóng tệp SQLite đang mở bằng SqliteConnection.BackupDatabase để đảm bảo nhất quán tuyệt đối với WAL Mode.
    /// </summary>
    public async Task<(bool Success, string Message)> BackupDatabaseAsync(string destinationFilePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(destinationFilePath))
            {
                return (false, "Đường dẫn tệp sao lưu không hợp lệ.");
            }

            var fullDest = Path.GetFullPath(destinationFilePath);
            var fullSource = Path.GetFullPath(_connectionFactory.DatabasePath);
            if (string.Equals(fullDest, fullSource, StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Không thể ghi đè trực tiếp lên tệp CSDL đang hoạt động.");
            }

            var destDir = Path.GetDirectoryName(fullDest);
            if (!string.IsNullOrEmpty(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            if (File.Exists(fullDest))
            {
                File.Delete(fullDest);
            }

            await using var sourceConn = await _connectionFactory.CreateSqliteConnectionAsync();
            var destCs = new SqliteConnectionStringBuilder
            {
                DataSource = fullDest,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();

            await using var destConn = new SqliteConnection(destCs);
            await destConn.OpenAsync();

            sourceConn.BackupDatabase(destConn);
            return (true, $"Đã sao lưu an toàn CSDL SQLite (WAL) tới: {Path.GetFileName(fullDest)}");
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi sao lưu CSDL: {ex.Message}");
        }
    }

    /// <summary>
    /// Khôi phục CSDL từ tệp .db dự phòng: xác thực cấu trúc bảng, tự tạo bản sao phòng hộ trước khi ghi đè và giải phóng kết nối cũ.
    /// </summary>
    public async Task<(bool Success, string Message)> RestoreDatabaseAsync(string sourceBackupPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourceBackupPath) || !File.Exists(sourceBackupPath))
            {
                return (false, "Không tìm thấy tệp CSDL nguồn để khôi phục.");
            }

            var fullSource = Path.GetFullPath(sourceBackupPath);
            var fullTarget = Path.GetFullPath(_connectionFactory.DatabasePath);
            if (string.Equals(fullSource, fullTarget, StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Tệp nguồn trùng với CSDL đang sử dụng.");
            }

            // 1. Xác thực tệp nguồn có phải SQLite hợp lệ chứa các bảng lõi PharmacyM
            var probeCs = new SqliteConnectionStringBuilder
            {
                DataSource = fullSource,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using (var probeConn = new SqliteConnection(probeCs))
            {
                await probeConn.OpenAsync();
                var coreTableCount = await probeConn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name IN ('Users', 'Medicines', 'MedicineBatches', 'Invoices');");
                if (coreTableCount < 4)
                {
                    return (false, "Tệp được chọn không phải bản sao lưu hợp lệ của PharmacyM.");
                }
            }

            // 2. Tạo bản sao lưu tự động trước khi khôi phục
            var safetyBackup = Path.Combine(
                _connectionFactory.BackupsDirectory,
                $"pre_restore_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            await BackupDatabaseAsync(safetyBackup);

            // 3. Đóng toàn bộ connection pool và dọn tệp -wal / -shm cũ trước khi ghi đè
            SqliteConnection.ClearAllPools();

            foreach (var suffix in new[] { "-wal", "-shm" })
            {
                var sidecar = fullTarget + suffix;
                if (File.Exists(sidecar))
                {
                    File.Delete(sidecar);
                }
            }

            File.Copy(fullSource, fullTarget, overwrite: true);

            // 4. Đồng bộ lại schema / trạng thái lô hết hạn sau khi khôi phục
            await _databaseInitializer.InitializeAsync();

            return (true, $"Đã khôi phục CSDL từ '{Path.GetFileName(fullSource)}' thành công (bản dự phòng cũ lưu tại Backups).");
        }
        catch (Exception ex)
        {
            return (false, $"Lỗi khôi phục CSDL: {ex.Message}");
        }
    }
}
