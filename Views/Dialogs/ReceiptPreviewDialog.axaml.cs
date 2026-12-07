using System;
using Avalonia.Controls;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views.Dialogs;

public partial class ReceiptPreviewDialog : Window
{
    private ReceiptPreviewViewModel? _subscribedVm;

    public ReceiptPreviewDialog()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.CloseRequested -= HandleCloseRequested;
        }

        _subscribedVm = DataContext as ReceiptPreviewViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.CloseRequested += HandleCloseRequested;
        }
    }

    private void HandleCloseRequested()
    {
        Close();
    }
}
