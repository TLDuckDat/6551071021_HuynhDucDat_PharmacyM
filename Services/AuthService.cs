using System;
using System.Threading.Tasks;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

// Xử lý xác thực tài khoản đăng nhập với bảng Users và mật khẩu BCrypt
public class AuthService
{
    private readonly UserRepository _userRepository;
    private readonly UserSession _session;

    public AuthService(UserRepository userRepository, UserSession session)
    {
        _userRepository = userRepository;
        _session = session;
    }

    // Kiểm tra tên đăng nhập & mật khẩu, lưu phiên làm việc nếu hợp lệ
    public async Task<(bool Success, User? User, string ErrorMessage)> LoginAsync(string username, string password)
    {
        // Chuẩn hóa: tài khoản chữ thường không khoảng trắng, mật khẩu bỏ khoảng trắng đầu/cuối
        var normalizedUsername = (username ?? string.Empty).Trim().ToLowerInvariant();
        var trimmedPassword = (password ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(normalizedUsername))
        {
            return (false, null, "Vui lòng nhập tên đăng nhập.");
        }

        if (string.IsNullOrEmpty(trimmedPassword))
        {
            return (false, null, "Vui lòng nhập mật khẩu.");
        }

        // Chỉ tìm tài khoản đang hoạt động
        var user = await _userRepository.GetByUsernameAsync(normalizedUsername);
        if (user is null)
        {
            return (false, null, "Sai tài khoản hoặc mật khẩu, hoặc tài khoản đã bị khóa.");
        }

        // Đối chiếu mật khẩu với chuỗi hash BCrypt trong DB
        bool isValidPassword;
        try
        {
            isValidPassword = BCrypt.Net.BCrypt.Verify(trimmedPassword, user.PasswordHash);
        }
        catch (Exception)
        {
            isValidPassword = false;
        }

        if (!isValidPassword)
        {
            return (false, null, "Sai tài khoản hoặc mật khẩu, hoặc tài khoản đã bị khóa.");
        }

        _session.SetUser(user);
        return (true, user, string.Empty);
    }

    // Xóa thông tin phiên đăng nhập hiện tại
    public void Logout()
    {
        _session.Clear();
    }

    /// <summary>Xác thực mật khẩu của một tài khoản Admin đang hoạt động (dùng duyệt đổi trả quá 48h — UC-03)</summary>
    public async Task<User?> VerifyAdminPasswordAsync(string password)
    {
        var trimmedPassword = (password ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmedPassword)) return null;

        var admins = await _userRepository.GetActiveAdminsAsync();
        foreach (var admin in admins)
        {
            try
            {
                if (BCrypt.Net.BCrypt.Verify(trimmedPassword, admin.PasswordHash))
                {
                    return admin;
                }
            }
            catch (Exception)
            {
                // Bỏ qua hash lỗi nếu có
            }
        }

        return null;
    }
}
