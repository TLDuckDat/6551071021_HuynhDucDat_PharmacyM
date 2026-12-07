using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _username = "admin";

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string LoggedInDisplayName { get; private set; } = "DS. Nguyễn Minh Quân - Admin";

    public event Action<bool>? CloseRequested;

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    [RelayCommand]
    private void Login()
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorMessage = "Vui lòng nhập tên đăng nhập.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Vui lòng nhập mật khẩu (mặc định demo: admin123).";
            return;
        }

        if (Username.Trim().Equals("admin", StringComparison.OrdinalIgnoreCase) && Password == "admin123")
        {
            ErrorMessage = string.Empty;
            LoggedInDisplayName = "DS. Nguyễn Minh Quân - Admin";
            CloseRequested?.Invoke(true);
            return;
        }

        if (Username.Trim().Equals("cashier", StringComparison.OrdinalIgnoreCase) && Password == "123456")
        {
            ErrorMessage = string.Empty;
            LoggedInDisplayName = "DSĐH. Trần Thu Hà - Thu ngân";
            CloseRequested?.Invoke(true);
            return;
        }

        ErrorMessage = "Sai tài khoản hoặc mật khẩu! Thử: admin / admin123.";
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(false);
    }
}
