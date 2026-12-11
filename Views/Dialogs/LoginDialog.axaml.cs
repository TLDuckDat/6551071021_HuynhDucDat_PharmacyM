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
        Closed += OnWindowClosed;
    }

    // Đăng ký lại sự kiện đóng cửa sổ mỗi khi DataContext thay đổi
    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        Unsubscribe();
        _subscribedVm = DataContext as LoginViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.CancelRequested += HandleCancelRequested;
        }
    }

    // Hủy đăng ký sự kiện khi cửa sổ đóng để tránh rò rỉ bộ nhớ
    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.CancelRequested -= HandleCancelRequested;
            _subscribedVm = null;
        }
    }

    private void HandleCancelRequested()
    {
        Close(false);
    }
}
