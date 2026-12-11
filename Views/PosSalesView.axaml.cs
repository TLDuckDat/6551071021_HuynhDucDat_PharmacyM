using System;
using Avalonia.Controls;
using Avalonia.Input;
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
        KeyDown += OnViewKeyDown;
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

    /// <summary>Phím tắt bán hàng nhanh theo FR-03.01: F2 (Tìm kiếm), F9 (Thanh toán), Esc (Xóa tìm kiếm)</summary>
    private void OnViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (_subscribedVm is null) return;

        switch (e.Key)
        {
            case Key.F2:
                SearchTextBox.Focus();
                SearchTextBox.SelectAll();
                e.Handled = true;
                break;

            case Key.F9:
                if (_subscribedVm.CheckoutAndPrintCommand.CanExecute(null))
                {
                    _subscribedVm.CheckoutAndPrintCommand.Execute(null);
                    e.Handled = true;
                }
                break;

            case Key.Escape:
                _subscribedVm.ClearSearchOrSelection();
                e.Handled = true;
                break;

            case Key.Enter when SearchTextBox.IsFocused:
                if (_subscribedVm.QuickScanOrAddCommand.CanExecute(null))
                {
                    _subscribedVm.QuickScanOrAddCommand.Execute(null);
                    e.Handled = true;
                }
                break;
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
