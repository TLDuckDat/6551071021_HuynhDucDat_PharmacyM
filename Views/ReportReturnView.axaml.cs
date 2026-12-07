using System;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views;

public partial class ReportReturnView : UserControl
{
    private ReportReturnViewModel? _subscribedVm;

    public ReportReturnView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestExportCsvFile -= HandleExportCsvPicker;
        }

        _subscribedVm = DataContext as ReportReturnViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestExportCsvFile += HandleExportCsvPicker;
        }
    }

    private async void HandleExportCsvPicker()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Xuất báo cáo Doanh thu & Lãi gộp (.csv)",
            SuggestedFileName = $"BaoCao_LaiGop_{DateTime.Now:yyyyMMdd}.csv",
            DefaultExtension = "csv"
        });

        if (file is not null)
        {
            _subscribedVm.ReportStatusMessage = $"Đã chọn xuất báo cáo CSV tới: {file.Name}";
        }
    }
}
