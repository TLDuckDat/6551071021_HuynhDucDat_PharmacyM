using System;
using System.Diagnostics;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PharmacyManagement.ViewModels;
using PharmacyManagement.Views.Dialogs;

namespace PharmacyManagement.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? _subscribedVm;
    private bool _initialized;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Opened += OnWindowOpened;
        Closed += OnWindowClosed;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenShiftDialog -= HandleOpenShiftDialog;
        }

        _subscribedVm = DataContext as MainWindowViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenShiftDialog += HandleOpenShiftDialog;
        }
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_initialized || _subscribedVm is null) return;
        _initialized = true;

        try
        {
            await _subscribedVm.InitializeAfterOpenAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainWindow Init Error] {ex}");
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.RequestOpenShiftDialog -= HandleOpenShiftDialog;
            _subscribedVm.DetachEvents();
            _subscribedVm = null;
        }
    }

    private async void HandleOpenShiftDialog()
    {
        if (_subscribedVm is null) return;

        try
        {
            var vm = App.Services.GetRequiredService<ShiftDialogViewModel>();
            await vm.InitializeAsync();

            var dialog = new ShiftDialog { DataContext = vm };
            var confirmed = await dialog.ShowDialog<bool>(this);
            if (confirmed)
            {
                _subscribedVm.ApplyShiftState(vm.ShiftIsOpenResult, vm.ResultShiftBadgeText);
                await _subscribedVm.CurrentPage.LoadAsync();
            }
            else
            {
                await _subscribedVm.RefreshShiftStateAsync();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ShiftDialog Error] {ex}");
        }
    }
}
