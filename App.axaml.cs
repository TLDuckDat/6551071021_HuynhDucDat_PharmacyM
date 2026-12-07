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
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views;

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
            string dbStatus = "SQLite WAL sẵn sàng • Dữ liệu mẫu trực quan";
            try
            {
                // 2. Chạy đồng bộ an toàn qua Task.Run để tránh deadlock và đảm bảo DB sẵn sàng trước khi mở MainWindow
                var dbInitializer = Services.GetRequiredService<DatabaseInitializer>();
                Task.Run(() => dbInitializer.InitializeAsync()).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SQLite Init Error] {ex}");
                dbStatus = $"Lỗi khởi tạo SQLite: {ex.Message}";
            }

            // 3. Mở MainWindow
            var mainVm = Services.GetRequiredService<MainWindowViewModel>();
            mainVm.DbStatusMessage = dbStatus;

            desktop.MainWindow = new MainWindow
            {
                DataContext = mainVm
            };
        }

        base.OnFrameworkInitializationCompleted();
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

        // --- ViewModels (UI Scaffolding + Mock Data) ---
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<InventoryViewModel>();
        services.AddSingleton<PosSalesViewModel>();
        services.AddSingleton<ReportReturnViewModel>();

        services.AddTransient<LoginViewModel>();
        services.AddTransient<ShiftDialogViewModel>();
        services.AddTransient<ReceiptPreviewViewModel>();
        services.AddTransient<MainWindowViewModel>();
    }
}
