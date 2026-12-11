using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using PharmacyManagement.Data;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Services;

namespace PharmacyManagement.Tests;

/// <summary>Cơ sở dữ liệu SQLite tạm tách biệt hoàn toàn cho từng test tích hợp</summary>
public sealed class TestDbFixture : IAsyncDisposable
{
    public string TempDirectory { get; }
    public string DbPath { get; }
    public SqliteConnectionFactory ConnectionFactory { get; }
    public DatabaseInitializer Initializer { get; }

    public UserRepository UserRepo { get; }
    public CashShiftRepository ShiftRepo { get; }
    public MedicineRepository MedicineRepo { get; }
    public InteractionRepository InteractionRepo { get; }
    public InvoiceRepository InvoiceRepo { get; }
    public SalesReturnRepository SalesReturnRepo { get; }

    public UserSession UserSession { get; }
    public AuthService AuthService { get; }
    public StockDisplayFormatter StockFormatter { get; }
    public TaxRoundingService TaxService { get; }
    public FefoService FefoService { get; }
    public InteractionCheckerService InteractionChecker { get; }
    public ShiftService ShiftService { get; }
    public CheckoutService CheckoutService { get; }
    public SalesReturnService SalesReturnService { get; }
    public ExcelImportService ExcelImportService { get; }
    public BackupService BackupService { get; }
    public CsvExportService CsvExportService { get; }

    public TestDbFixture()
    {
        TempDirectory = Path.Combine(Path.GetTempPath(), $"PharmacyM_Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(TempDirectory);
        DbPath = Path.Combine(TempDirectory, "test_pharmacym.db");

        ConnectionFactory = new SqliteConnectionFactory(DbPath);
        Initializer = new DatabaseInitializer(ConnectionFactory);

        UserRepo = new UserRepository(ConnectionFactory);
        ShiftRepo = new CashShiftRepository(ConnectionFactory);
        MedicineRepo = new MedicineRepository(ConnectionFactory);
        InteractionRepo = new InteractionRepository(ConnectionFactory);
        InvoiceRepo = new InvoiceRepository(ConnectionFactory);
        SalesReturnRepo = new SalesReturnRepository(ConnectionFactory);

        UserSession = new UserSession();
        AuthService = new AuthService(UserRepo, UserSession);
        StockFormatter = new StockDisplayFormatter();
        TaxService = new TaxRoundingService();
        FefoService = new FefoService(MedicineRepo);
        InteractionChecker = new InteractionCheckerService(InteractionRepo);
        ShiftService = new ShiftService(ShiftRepo);
        CheckoutService = new CheckoutService(ConnectionFactory, ShiftRepo, MedicineRepo, InvoiceRepo, FefoService, TaxService);
        SalesReturnService = new SalesReturnService(ConnectionFactory, InvoiceRepo, SalesReturnRepo, MedicineRepo, ShiftRepo, TaxService, AuthService);
        ExcelImportService = new ExcelImportService(ConnectionFactory, MedicineRepo, InteractionRepo, TaxService);
        BackupService = new BackupService(ConnectionFactory, Initializer);
        CsvExportService = new CsvExportService();
    }

    public Task InitializeAsync() => Initializer.InitializeAsync();

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(TempDirectory))
            {
                Directory.Delete(TempDirectory, recursive: true);
            }
        }
        catch
        {
            // Bỏ qua lỗi dọn thư mục tạm trên Windows nếu còn lock ngắn
        }
        return ValueTask.CompletedTask;
    }
}
