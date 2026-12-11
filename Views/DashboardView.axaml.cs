using System;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views;

public partial class DashboardView : UserControl
{
    private DashboardViewModel? _subscribedVm;

    public DashboardView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestBackupDatabaseFile -= HandleBackupFilePicker;
            _subscribedVm.RequestRestoreDatabaseFile -= HandleRestoreFilePicker;
        }

        _subscribedVm = DataContext as DashboardViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestBackupDatabaseFile += HandleBackupFilePicker;
            _subscribedVm.RequestRestoreDatabaseFile += HandleRestoreFilePicker;
        }
    }

    private async void HandleBackupFilePicker()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Chọn nơi lưu bản sao lưu CSDL SQLite (.db)",
            SuggestedFileName = $"pharmacym_backup_{DateTime.Now:yyyyMMdd_HHmm}.db",
            DefaultExtension = "db",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("SQLite Database (*.db)") { Patterns = new[] { "*.db" } }
            }
        });

        var localPath = file?.TryGetLocalPath();
        if (!string.IsNullOrEmpty(localPath))
        {
            await _subscribedVm.ExecuteBackupAsync(localPath);
        }
    }

    private async void HandleRestoreFilePicker()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn tệp CSDL (.db) để khôi phục",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("SQLite Database (*.db)") { Patterns = new[] { "*.db", "*.sqlite" } }
            }
        });

        var localPath = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(localPath))
        {
            await _subscribedVm.ExecuteRestoreAsync(localPath);
        }
    }
}
