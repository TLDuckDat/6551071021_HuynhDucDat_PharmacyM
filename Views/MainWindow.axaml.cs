using System;
using Avalonia.Controls;
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views.Dialogs;

namespace PharmacyManagement.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _subscribedVm;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenShiftDialog -= HandleOpenShiftDialog;
            _subscribedVm.RequestOpenLoginDialog -= HandleOpenLoginDialog;
        }

        _subscribedVm = DataContext as MainWindowViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenShiftDialog += HandleOpenShiftDialog;
            _subscribedVm.RequestOpenLoginDialog += HandleOpenLoginDialog;
        }
    }

    private async void HandleOpenShiftDialog()
    {
        if (_subscribedVm is null) return;

        var vm = new ShiftDialogViewModel
        {
            IsCloseShiftMode = _subscribedVm.IsShiftOpen
        };
        var dialog = new ShiftDialog { DataContext = vm };
        var confirmed = await dialog.ShowDialog<bool>(this);
        if (confirmed)
        {
            _subscribedVm.ApplyShiftState(vm.ShiftIsOpenResult, vm.ResultShiftBadgeText);
        }
    }

    private async void HandleOpenLoginDialog()
    {
        if (_subscribedVm is null) return;

        var vm = new LoginViewModel();
        var dialog = new LoginDialog { DataContext = vm };
        var loggedIn = await dialog.ShowDialog<bool>(this);
        if (loggedIn)
        {
            _subscribedVm.CurrentUserDisplay = vm.LoggedInDisplayName;
        }
    }
}
