using System;
using Avalonia.Controls;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views.Dialogs;

public partial class LoginDialog : Window
{
    private LoginViewModel? _subscribedVm;

    public LoginDialog()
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

        _subscribedVm = DataContext as LoginViewModel;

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
