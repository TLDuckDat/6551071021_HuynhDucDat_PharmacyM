using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

// ViewModel cho hộp thoại đăng nhập
public partial class LoginViewModel : ViewModelBase
{
    private readonly AuthService? _authService;
    private readonly CredentialStoreService? _credentialStore;

    // Cờ tránh vòng lặp sự kiện khi tự động điền tài khoản/mật khẩu từ AppData
    private bool _isAutoFilling;
    private bool _passwordWasAutoFilled;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private bool _rememberPassword;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    // Sự kiện báo ra ngoài khi đăng nhập thành công hoặc người dùng bấm Đóng
    public event Action<User>? LoginSucceeded;
    public event Action? CancelRequested;

    public LoginViewModel()
    {
    }

    public LoginViewModel(AuthService authService, CredentialStoreService credentialStore)
    {
        _authService = authService;
        _credentialStore = credentialStore;

        LoadLastSavedCredential();
    }

    // Tự động điền tài khoản gần nhất nếu trước đó có tick Ghi nhớ mật khẩu
    private void LoadLastSavedCredential()
    {
        if (_credentialStore is null) return;

        var saved = _credentialStore.LoadLastCredential();
        if (saved is null) return;

        _isAutoFilling = true;
        try
        {
            Username = saved.Value.Username;
            Password = saved.Value.Password;
            RememberPassword = true;
            _passwordWasAutoFilled = true;
        }
        finally
        {
            _isAutoFilling = false;
        }
    }

    // Tự nạp mật khẩu đã lưu khi đổi tên đăng nhập, hoặc xóa mật khẩu tự điền cũ
    partial void OnUsernameChanged(string value)
    {
        if (_isAutoFilling || _credentialStore is null) return;

        var savedPassword = _credentialStore.GetSavedPassword(value);
        _isAutoFilling = true;
        try
        {
            if (savedPassword is not null)
            {
                Password = savedPassword;
                RememberPassword = true;
                _passwordWasAutoFilled = true;
            }
            else if (_passwordWasAutoFilled)
            {
                Password = string.Empty;
                RememberPassword = false;
                _passwordWasAutoFilled = false;
            }
        }
        finally
        {
            _isAutoFilling = false;
        }
    }

    partial void OnPasswordChanged(string value)
    {
        if (!_isAutoFilling)
        {
            _passwordWasAutoFilled = false;
        }
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        if (_authService is null)
        {
            ErrorMessage = "Dịch vụ xác thực chưa được khởi tạo.";
            return;
        }

        ErrorMessage = string.Empty;
        IsBusy = true;

        try
        {
            // Chuẩn hóa tài khoản về chữ thường và bỏ khoảng trắng thừa ở tài khoản, mật khẩu
            var normalizedUsername = Username.Trim().ToLowerInvariant();
            var trimmedPassword = Password.Trim();

            _isAutoFilling = true;
            Username = normalizedUsername;
            _isAutoFilling = false;

            // Chạy xác thực BCrypt ở luồng nền để không làm đơ giao diện
            var (success, user, error) = await Task.Run(() => _authService.LoginAsync(normalizedUsername, trimmedPassword));

            if (!success || user is null)
            {
                ErrorMessage = error;
                return;
            }

            // Lưu hoặc xóa mật khẩu trong AppData theo lựa chọn của người dùng
            if (RememberPassword)
            {
                _credentialStore?.Save(normalizedUsername, trimmedPassword);
            }
            else
            {
                _credentialStore?.Remove(normalizedUsername);
            }

            Password = string.Empty;
            LoginSucceeded?.Invoke(user);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi kết nối cơ sở dữ liệu: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CancelRequested?.Invoke();
    }
}
