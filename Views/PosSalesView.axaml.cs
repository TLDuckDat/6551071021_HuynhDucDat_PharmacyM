using System;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views.Dialogs;

namespace PharmacyManagement.Views;

public partial class PosSalesView : UserControl
{
    private PosSalesViewModel? _subscribedVm;

    public PosSalesView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestPickPrescriptionImage -= HandlePickPrescriptionImage;
            _subscribedVm.RequestOpenReceiptPreview -= HandleOpenReceiptPreview;
        }

        _subscribedVm = DataContext as PosSalesViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestPickPrescriptionImage += HandlePickPrescriptionImage;
            _subscribedVm.RequestOpenReceiptPreview += HandleOpenReceiptPreview;
        }
    }

    private async void HandlePickPrescriptionImage()
    {
        if (_subscribedVm is null) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn ảnh chụp Đơn thuốc ETC",
            AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.ImageAll }
        });

        if (files.Count > 0)
        {
            var localPath = files[0].TryGetLocalPath();
            if (!string.IsNullOrEmpty(localPath))
            {
                _subscribedVm.SetPrescriptionImageFromPath(localPath);
            }
            else
            {
                _subscribedVm.PrescriptionFileName = files[0].Name;
            }
        }
    }

    private async void HandleOpenReceiptPreview(ReceiptPreviewViewModel receiptVm)
    {
        if (TopLevel.GetTopLevel(this) is Window ownerWindow)
        {
            var dialog = new ReceiptPreviewDialog { DataContext = receiptVm };
            await dialog.ShowDialog(ownerWindow);
        }
    }
}
