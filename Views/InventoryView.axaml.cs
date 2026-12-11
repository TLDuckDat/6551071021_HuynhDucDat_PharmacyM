using System;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.DependencyInjection;
using PharmacyManagement.Models;
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views.Dialogs;

namespace PharmacyManagement.Views;

public partial class InventoryView : UserControl
{
    private InventoryViewModel? _subscribedVm;

    public InventoryView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenMedicineEditor -= HandleOpenMedicineEditor;
            _subscribedVm.RequestOpenBatchImport -= HandleOpenBatchImport;
            _subscribedVm.RequestPickExcelImportFile -= HandlePickExcelImportFile;
            _subscribedVm.RequestSaveExcelTemplateFile -= HandleSaveExcelTemplateFile;
        }

        _subscribedVm = DataContext as InventoryViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenMedicineEditor += HandleOpenMedicineEditor;
            _subscribedVm.RequestOpenBatchImport += HandleOpenBatchImport;
            _subscribedVm.RequestPickExcelImportFile += HandlePickExcelImportFile;
            _subscribedVm.RequestSaveExcelTemplateFile += HandleSaveExcelTemplateFile;
        }
    }

    private async void HandleOpenMedicineEditor(Medicine? editingMedicine)
    {
        if (_subscribedVm is null || TopLevel.GetTopLevel(this) is not Window ownerWindow) return;

        var vm = App.Services.GetRequiredService<MedicineEditorViewModel>();
        if (editingMedicine is not null)
        {
            vm.LoadForEdit(editingMedicine);
        }

        var dialog = new MedicineEditorDialog { DataContext = vm };
        var saved = await dialog.ShowDialog<bool>(ownerWindow);
        if (saved)
        {
            await _subscribedVm.LoadAsync();
            _subscribedVm.StatusMessage = $"✓ {vm.ResultMessage}";
        }
    }

    private async void HandleOpenBatchImport(int? preselectedMedicineId)
    {
        if (_subscribedVm is null || TopLevel.GetTopLevel(this) is not Window ownerWindow) return;

        var vm = App.Services.GetRequiredService<BatchImportViewModel>();
        await vm.InitializeAsync(preselectedMedicineId);

        var dialog = new BatchImportDialog { DataContext = vm };
        var saved = await dialog.ShowDialog<bool>(ownerWindow);
        if (saved)
        {
            await _subscribedVm.LoadAsync();
            _subscribedVm.StatusMessage = $"✓ {vm.ResultMessage}";
        }
    }

    private async void HandlePickExcelImportFile()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn tệp Excel (.xlsx) chứa dữ liệu nhập vào PharmacyM",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Excel Workbook (*.xlsx)") { Patterns = new[] { "*.xlsx" } }
            }
        });

        var localPath = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(localPath))
        {
            await _subscribedVm.ExecuteImportExcelAsync(localPath);
        }
    }

    private async void HandleSaveExcelTemplateFile()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu tệp mẫu nhập dữ liệu Excel (.xlsx)",
            SuggestedFileName = $"PharmacyM_Import_Template_{DateTime.Now:yyyyMMdd}.xlsx",
            DefaultExtension = "xlsx",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Excel Workbook (*.xlsx)") { Patterns = new[] { "*.xlsx" } }
            }
        });

        var localPath = file?.TryGetLocalPath();
        if (!string.IsNullOrEmpty(localPath))
        {
            await _subscribedVm.ExecuteExportExcelTemplateAsync(localPath);
        }
    }
}
