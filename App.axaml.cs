using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using PharmacyManagement.Data;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;
using PharmacyManagement.Services;
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views;
using PharmacyManagement.Views.Dialogs;

namespace PharmacyManagement;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Design.IsDesignMode)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        // 1. Cấu hình Dependency Injection
        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string dbStatus = "SQLite WAL sẵn sàng";
            try
            {
                // 2. Đảm bảo DB & tài khoản seed sẵn sàng trước khi mở màn hình Đăng nhập
                var dbInitializer = Services.GetRequiredService<DatabaseInitializer>();
                Task.Run(() => dbInitializer.InitializeAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SQLite Init Error] {ex}");
                dbStatus = $"Lỗi khởi tạo SQLite: {ex.Message}";
            }

            // 3. Mở màn hình Đăng nhập đầu tiên
            ShowLoginWindow(desktop, dbStatus, showImmediately: false);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ShowLoginWindow(
        IClassicDesktopStyleApplicationLifetime desktop,
        string dbStatus,
        bool showImmediately)
    {
        var loginVm = Services.GetRequiredService<LoginViewModel>();
        var loginWindow = new LoginDialog
        {
            DataContext = loginVm
        };

        void OnLoginSucceeded(User user)
        {
            loginVm.LoginSucceeded -= OnLoginSucceeded;
            ShowMainWindow(desktop, user, dbStatus, loginWindow);
        }

        loginVm.LoginSucceeded += OnLoginSucceeded;
        loginWindow.Closed += (_, _) => loginVm.LoginSucceeded -= OnLoginSucceeded;

        desktop.MainWindow = loginWindow;
        if (showImmediately)
        {
            loginWindow.Show();
        }
    }

    private static void ShowMainWindow(
        IClassicDesktopStyleApplicationLifetime desktop,
        User authenticatedUser,
        string dbStatus,
        Window previousWindow)
    {
        var mainVm = Services.GetRequiredService<MainWindowViewModel>();
        mainVm.DbStatusMessage = dbStatus;
        mainVm.ApplyAuthenticatedUser(authenticatedUser);

        var mainWindow = new MainWindow
        {
            DataContext = mainVm
        };

        void OnRequestLogout()
        {
            mainVm.RequestLogout -= OnRequestLogout;
            Services.GetRequiredService<AuthService>().Logout();
            ShowLoginWindow(desktop, dbStatus, showImmediately: true);
            mainWindow.Close();
        }

        mainVm.RequestLogout += OnRequestLogout;
        mainWindow.Closed += (_, _) => mainVm.RequestLogout -= OnRequestLogout;

        // Đổi MainWindow trước khi đóng cửa sổ Login để không thoát ứng dụng
        desktop.MainWindow = mainWindow;
        mainWindow.Show();
        previousWindow.Close();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // --- Tầng Data & SQLite ---
        var sqliteFactory = new SqliteConnectionFactory();
        services.AddSingleton(sqliteFactory);
        services.AddSingleton<IDbConnectionFactory>(sqliteFactory);
        services.AddSingleton<DatabaseInitializer>();

        // --- Repositories ---
        services.AddSingleton<UserRepository>();
        services.AddSingleton<CashShiftRepository>();
        services.AddSingleton<MedicineRepository>();
        services.AddSingleton<InteractionRepository>();
        services.AddSingleton<InvoiceRepository>();
        services.AddSingleton<SalesReturnRepository>();

        // --- Services ---
        services.AddSingleton<UserSession>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<CredentialStoreService>();
        services.AddSingleton<StockDisplayFormatter>();
        services.AddSingleton<TaxRoundingService>();
        services.AddSingleton<FefoService>();
        services.AddSingleton<InteractionCheckerService>();
        services.AddSingleton<VietQrService>();
        services.AddSingleton<ShiftService>();
        services.AddSingleton<CheckoutService>();
        services.AddSingleton<SalesReturnService>();
        services.AddSingleton<BackupService>();
        services.AddSingleton<CsvExportService>();
        services.AddSingleton<ExcelImportService>();

        // --- ViewModels ---
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<InventoryViewModel>();
        services.AddSingleton<PosSalesViewModel>();
        services.AddSingleton<ReportReturnViewModel>();

        services.AddTransient<LoginViewModel>();
        services.AddTransient<ShiftDialogViewModel>();
        services.AddTransient<ReceiptPreviewViewModel>();
        services.AddTransient<MedicineEditorViewModel>();
        services.AddTransient<BatchImportViewModel>();
        services.AddTransient<MainWindowViewModel>();
    }
}
