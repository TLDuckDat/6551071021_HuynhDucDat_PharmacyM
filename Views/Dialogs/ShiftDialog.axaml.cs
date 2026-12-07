using System;
using Avalonia.Controls;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views.Dialogs;

public partial class ShiftDialog : Window
{
    private ShiftDialogViewModel? _subscribedVm;

    public ShiftDialog()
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

        _subscribedVm = DataContext as ShiftDialogViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.CloseRequested += HandleCloseRequested;
        }
    }

    private void HandleCloseRequested(bool result)
    {
        Close(result);
    }
}
