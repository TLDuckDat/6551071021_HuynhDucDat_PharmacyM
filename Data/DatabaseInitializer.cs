using System;
using System.Threading.Tasks;
using Dapper;

namespace PharmacyManagement.Data
{
    public class DatabaseInitializer
    {
        private readonly SqliteConnectionFactory _connectionFactory;

        public DatabaseInitializer(SqliteConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task InitializeAsync()
        {
            await using var conn = await _connectionFactory.CreateSqliteConnectionAsync();

            const string schemaSql =
            """
                CREATE TABLE IF NOT EXISTS Users (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    FullName TEXT NOT NULL,
                    Role TEXT NOT NULL CHECK (Role IN ('Admin', 'Cashier')),
                    IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1))
                );

                CREATE TABLE IF NOT EXISTS CashShifts (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    CashierId INTEGER NOT NULL REFERENCES Users(Id),
                    OpenedAt TEXT NOT NULL,
                    ClosedAt TEXT NULL,
                    OpeningCash INTEGER NOT NULL DEFAULT 0 CHECK (OpeningCash >= 0),
                    SystemCash INTEGER NOT NULL DEFAULT 0 CHECK (SystemCash >= 0),
                    SystemTransfer INTEGER NOT NULL DEFAULT 0 CHECK (SystemTransfer >= 0),
                    CashRefundTotal INTEGER NOT NULL DEFAULT 0 CHECK (CashRefundTotal >= 0),
                    ActualCash INTEGER NULL CHECK (ActualCash IS NULL OR ActualCash >= 0),
                    Discrepancy INTEGER NULL,
                    Note TEXT NULL,
                    Status TEXT NOT NULL DEFAULT 'Open' CHECK (Status IN ('Open', 'Closed'))
                );

                CREATE TABLE IF NOT EXISTS Medicines (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Code TEXT NOT NULL UNIQUE,
                    Name TEXT NOT NULL,
                    ActiveIngredient TEXT NOT NULL,
                    Category TEXT NOT NULL CHECK (Category IN ('OTC', 'ETC')),
                    VatRate INTEGER NOT NULL CHECK (VatRate IN (0, 5, 8, 10)),
                    BaseUnitName TEXT NOT NULL,
                    MinStockBase INTEGER NOT NULL DEFAULT 50 CHECK (MinStockBase >= 0),
                    IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1))
                );

                CREATE TABLE IF NOT EXISTS MedicineUnits (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    MedicineId INTEGER NOT NULL REFERENCES Medicines(Id) ON DELETE CASCADE,
                    UnitName TEXT NOT NULL,
                    ConversionRate INTEGER NOT NULL CHECK (ConversionRate >= 1),
                    Barcode TEXT NULL UNIQUE,
                    SalePrice INTEGER NOT NULL CHECK (SalePrice >= 0),
                    IsBaseUnit INTEGER NOT NULL DEFAULT 0 CHECK (IsBaseUnit IN (0, 1)),
                    UNIQUE(MedicineId, UnitName)
                );

                CREATE TABLE IF NOT EXISTS MedicineBatches (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    MedicineId INTEGER NOT NULL REFERENCES Medicines(Id),
                    BatchNumber TEXT NOT NULL,
                    ExpiryDate TEXT NOT NULL CHECK (ExpiryDate LIKE '____-__-__'),
                    ImportPricePerBase100 INTEGER NOT NULL CHECK (ImportPricePerBase100 >= 0),
                    QuantityBase INTEGER NOT NULL CHECK (QuantityBase >= 0),
                    Status TEXT NOT NULL DEFAULT 'Active' CHECK (Status IN ('Active', 'Quarantined', 'Expired')),
                    SupplierName TEXT NOT NULL,
                    ImportedAt TEXT NOT NULL,
                    Version INTEGER NOT NULL DEFAULT 1 CHECK (Version >= 1),
                    UNIQUE(MedicineId, BatchNumber)
                );

                CREATE TABLE IF NOT EXISTS DrugInteractions (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    IngredientA TEXT NOT NULL,
                    IngredientB TEXT NOT NULL,
                    Severity TEXT NOT NULL CHECK (Severity IN ('Moderate', 'Major')),
                    WarningMessage TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Invoices (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    InvoiceCode TEXT NOT NULL UNIQUE,
                    ShiftId INTEGER NOT NULL REFERENCES CashShifts(Id),
                    CashierId INTEGER NOT NULL REFERENCES Users(Id),
                    CreatedAt TEXT NOT NULL,
                    CustomerName TEXT NULL,
                    PaymentMethod TEXT NOT NULL CHECK (PaymentMethod IN ('Cash', 'Transfer')),
                    CashReceived INTEGER NOT NULL DEFAULT 0 CHECK (CashReceived >= 0),
                    DoctorName TEXT NULL,
                    PrescriptionImagePath TEXT NULL,
                    TotalPreTax INTEGER NOT NULL CHECK (TotalPreTax >= 0),
                    TotalVat INTEGER NOT NULL CHECK (TotalVat >= 0),
                    TotalAmount INTEGER NOT NULL CHECK (TotalAmount >= 0),
                    CHECK (TotalPreTax + TotalVat = TotalAmount)
                );

                CREATE TABLE IF NOT EXISTS InvoiceItems (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    InvoiceId INTEGER NOT NULL REFERENCES Invoices(Id) ON DELETE CASCADE,
                    BatchId INTEGER NOT NULL REFERENCES MedicineBatches(Id),
                    UnitId INTEGER NOT NULL REFERENCES MedicineUnits(Id),
                    QtySold INTEGER NOT NULL CHECK (QtySold > 0),
                    QtyBaseUnit INTEGER NOT NULL CHECK (QtyBaseUnit > 0),
                    VatRate INTEGER NOT NULL CHECK (VatRate IN (0, 5, 8, 10)),
                    PreTaxAmount INTEGER NOT NULL CHECK (PreTaxAmount >= 0),
                    VatAmount INTEGER NOT NULL CHECK (VatAmount >= 0),
                    FinalAmount INTEGER NOT NULL CHECK (FinalAmount >= 0),
                    UnitCostBase100 INTEGER NOT NULL CHECK (UnitCostBase100 >= 0),
                    CHECK (PreTaxAmount + VatAmount = FinalAmount)
                );

                CREATE TABLE IF NOT EXISTS SalesReturns (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    OriginalInvoiceId INTEGER NOT NULL REFERENCES Invoices(Id),
                    ShiftId INTEGER NOT NULL REFERENCES CashShifts(Id),
                    ApprovedBy INTEGER NOT NULL REFERENCES Users(Id),
                    CreatedAt TEXT NOT NULL,
                    Reason TEXT NOT NULL,
                    RefundMethod TEXT NOT NULL CHECK (RefundMethod IN ('Cash', 'Transfer')),
                    RefundAmount INTEGER NOT NULL CHECK (RefundAmount > 0)
                );

                CREATE TABLE IF NOT EXISTS SalesReturnItems (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ReturnId INTEGER NOT NULL REFERENCES SalesReturns(Id) ON DELETE CASCADE,
                    OriginalInvoiceItemId INTEGER NOT NULL REFERENCES InvoiceItems(Id),
                    BatchId INTEGER NOT NULL REFERENCES MedicineBatches(Id),
                    RestoreToStock INTEGER NOT NULL DEFAULT 1 CHECK (RestoreToStock IN (0, 1)),
                    QtyBaseReturned INTEGER NOT NULL CHECK (QtyBaseReturned > 0),
                    RefundLineAmount INTEGER NOT NULL CHECK (RefundLineAmount >= 0)
                );

                -- Chỉ mục tối ưu truy vấn
                CREATE INDEX IF NOT EXISTS idx_batches_fefo ON MedicineBatches(MedicineId, Status, ExpiryDate);
                CREATE INDEX IF NOT EXISTS idx_units_barcode ON MedicineUnits(Barcode);
                CREATE INDEX IF NOT EXISTS idx_invoices_created ON Invoices(CreatedAt);
                CREATE INDEX IF NOT EXISTS idx_items_invoice ON InvoiceItems(InvoiceId);
                CREATE INDEX IF NOT EXISTS idx_returnitems_orig ON SalesReturnItems(OriginalInvoiceItemId);

                -- Chỉ mục duy nhất có điều kiện (Partial Unique Indexes) bảo vệ quy tắc nghiệp vụ
                CREATE UNIQUE INDEX IF NOT EXISTS idx_cashshifts_single_open ON CashShifts(Status) WHERE Status = 'Open';
                CREATE UNIQUE INDEX IF NOT EXISTS idx_units_single_base ON MedicineUnits(MedicineId) WHERE IsBaseUnit = 1;
                CREATE UNIQUE INDEX IF NOT EXISTS idx_interactions_pair ON DrugInteractions(LOWER(IngredientA), LOWER(IngredientB));
            """;

            await conn.ExecuteAsync(schemaSql);
            await SeedData.SeedAsync(conn);

            var todayIso = DateTime.Today.ToString("yyyy-MM-dd");
            await conn.ExecuteAsync(
                "UPDATE MedicineBatches SET Status = 'Expired' WHERE Status = 'Active' AND ExpiryDate <= @Today;",
                new { Today = todayIso });
        }
    }
}