using System;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

// Lưu trạng thái người dùng đang đăng nhập trong suốt phiên chạy ứng dụng
public class UserSession
{
    public User? CurrentUser { get; private set; }

    public bool IsAuthenticated => CurrentUser is not null;

    public bool IsAdmin => string.Equals(CurrentUser?.Role, "Admin", StringComparison.OrdinalIgnoreCase);

    public bool IsCashier => string.Equals(CurrentUser?.Role, "Cashier", StringComparison.OrdinalIgnoreCase);

    // Chuỗi hiển thị tên nhân viên kèm vai trò trên Sidebar
    public string DisplayName => CurrentUser is null
        ? "Chưa đăng nhập"
        : $"{CurrentUser.FullName} - {(IsAdmin ? "Admin" : "Thu ngân")}";

    public void SetUser(User user)
    {
        CurrentUser = user;
    }

    public void Clear()
    {
        CurrentUser = null;
    }
}
