# PharmacyM — Ứng dụng Quản lý nhà thuốc

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12.x-8B44AC?style=flat-square)
![SQLite](https://img.shields.io/badge/SQLite-WAL%20Mode-003B57?style=flat-square&logo=sqlite)
![Architecture](https://img.shields.io/badge/Architecture-MVVM%20%2B%203--Layer-16A34A?style=flat-square)

> **PharmacyM** là ứng dụng Desktop quản lý nhà thuốc bán lẻ độc lập, được xây dựng để giải quyết các bài toán nghiệp vụ đặc thù ngành Dược: **tồn kho đa đơn vị tính (Hộp/Vỉ/Viên)**, **tự động tách lô xuất bán theo FEFO**, **cảnh báo tương tác thuốc & trùng hoạt chất**, **kiểm soát đơn thuốc kê đơn (ETC)**, **bóc tách thuế GTGT hỗn hợp** và **đổi trả một phần hoàn đúng lô gốc**.

---

## 📖 Tổng quan dự án

### Bối cảnh & Bài toán
Khác với các cửa hàng bán lẻ thông thường, hoạt động tại nhà thuốc đòi hỏi độ chính xác cao về cả mặt tồn kho lẫn an toàn dược lý:
- **Quy cách đóng gói nhiều tầng:** Thuốc thường được nhập theo *Hộp*, nhưng khi bán lẻ lại xuất linh hoạt theo *Hộp*, *Vỉ* hoặc *Viên*, dễ gây sai lệch tồn kho và giá vốn nếu không chuẩn hóa về đơn vị cơ sở.
- **Kiểm soát lô và hạn sử dụng:** Các lô thuốc khác nhau có hạn dùng khác nhau; cần ưu tiên xuất lô gần hạn trước (**FEFO**), cảnh báo sớm thuốc cận date và chặn bán các lô quá hạn hoặc đang biệt trữ.
- **An toàn khi bán thuốc:** Cần phát hiện sớm các cặp hoạt chất tương tác bất lợi hoặc trùng hoạt chất trong cùng đơn hàng, đồng thời lưu thông tin bác sĩ và hình ảnh đơn thuốc đối với nhóm thuốc kê đơn (**ETC**).
- **Tính toán thuế & đối soát tài chính:** Một hóa đơn có thể gồm nhiều mặt hàng với thuế suất GTGT khác nhau (`0%`, `5%`, `8%`, `10%`), đi kèm nhu cầu đổi trả một phần hoàn đúng lô gốc và đối soát quỹ tiền mặt theo ca.

### Mục tiêu của PharmacyM
- Cung cấp giải pháp quản lý nhà thuốc **độc lập, đóng gói gọn nhẹ**, chạy trực tiếp trên máy tính quầy mà không cần cài đặt Database Server phức tạp.
- Đảm bảo tính nhất quán dữ liệu cục bộ bằng **SQLite (WAL Mode)** kết hợp giao dịch nguyên tử (`BEGIN IMMEDIATE`) và khóa lạc quan (`Version`).
- Tách bạch rõ ràng giao diện, trạng thái và nghiệp vụ theo kiến trúc **Avalonia MVVM + 3-Layer**, thuận tiện cho việc bảo trì và mở rộng về sau.

### Vai trò người dùng
- **Admin (Dược sĩ trưởng):** Quản lý danh mục thuốc, cấu hình đa đơn vị tính, nhập lô, chuyển biệt trữ, quản trị luật tương tác thuốc, phê duyệt đổi trả, xem báo cáo lãi gộp và sao lưu/khôi phục dữ liệu.
- **Cashier (Nhân viên quầy):** Mở/chốt ca làm việc cá nhân, tra cứu thuốc, bán hàng tại quầy POS, ghi nhận đơn `ETC`, lập yêu cầu đổi trả và xem lịch sử hóa đơn.

---

## ✨ Tính năng chính

1. **Tổng quan Cảnh báo, Ca làm việc & Sao lưu (`DashboardView` + `ShiftDialog`)**
   - 4 thẻ KPI theo ngày: Doanh thu, Số hóa đơn, Số lô cận/hết hạn, Số mặt hàng tồn thấp.
   - Bảng cảnh báo hạn dùng phân loại **3 mức màu**: Đỏ (hết hạn hoặc `< 30 ngày`), Cam (`30–89 ngày`), Vàng (`90–179 ngày`) kèm thao tác **Biệt trữ ngay**.
   - Quản lý **Mở ca / Chốt ca**: đối soát tiền mặt, chuyển khoản và tiền hoàn trả; yêu cầu ghi chú giải trình nếu mức chênh lệch quỹ vượt `20.000 VNĐ`.
   - Sao lưu và khôi phục tệp SQLite an toàn trong khi ứng dụng đang chạy bằng `SqliteConnection.BackupDatabase()`.

2. **Quản lý Danh mục Thuốc Đa ĐVT, Nhập Lô & Biệt trữ (`InventoryView`)**
   - Quản lý thông tin thuốc (`OTC` / `ETC`), hoạt chất chính, thuế suất GTGT (`0%`, `5%`, `8%`, `10%`) và ngưỡng tồn tối thiểu.
   - **Đa đơn vị tính (Multi-UoM):** quy đổi tuyến tính về đơn vị cơ sở nhỏ nhất (`BaseUnit`), hiển thị tồn kho tách quy cách động (ví dụ: `5 Hộp, 2 Vỉ, 6 Viên`).
   - Nhập kho theo **Số lô – Hạn dùng**, tự quy đổi giá vốn đơn vị cơ sở (`ImportPricePerBase100`) và cho phép khóa lô sang trạng thái **Biệt trữ (`Quarantined`)** để ngừng bán ngay trên POS.
   - Quản trị danh mục **Luật tương tác thuốc** theo cặp hoạt chất (`Moderate` / `Major`).

3. **Bán hàng tại quầy POS Chuẩn FEFO (`PosSalesView`)**
   - Tìm kiếm nhanh (`F2`) theo tên thuốc, hoạt chất hoặc mã vạch; hỗ trợ chọn linh hoạt đơn vị bán và thanh toán nhanh (`F9`).
   - **Thuật toán FEFO tự động tách dòng:** ưu tiên trừ lô có hạn dùng gần nhất còn hiệu lực (`Status = 'Active'` và `ExpiryDate > Today`); tự động tách nhiều dòng chi tiết nếu số lượng mua vượt tồn lô đầu tiên; chặn bán lô hết hạn và lô biệt trữ.
   - **Cảnh báo Tương tác thuốc & Trùng hoạt chất:** kiểm tra chéo hoạt chất trong giỏ hàng và hiển thị banner cảnh báo theo mức độ (`Moderate` màu Cam, `Major`/trùng hoạt chất màu Đỏ).
   - **Kiểm soát đơn `ETC`:** yêu cầu nhập tên bệnh nhân, bác sĩ kê đơn và cho phép đính kèm ảnh chụp đơn thuốc lưu cục bộ tại `Data/Prescriptions/`.
   - **Thuế GTGT hỗn hợp & VietQR:** làm tròn thành tiền dòng về bội số `100 VNĐ` trước khi bóc tách ngược tiền trước thuế và VAT; tạo **mã VietQR động** chuẩn EMVCo bằng `QRCoder`.

4. **Đổi trả hàng một phần hoàn đúng Lô gốc (`ReportReturnView` — Tab Đổi trả)**
   - Tra cứu hóa đơn gốc, kiểm tra mốc thời gian `48 giờ` và chặn trả vượt tổng số lượng đã mua.
   - Cộng hoàn tồn kho về đúng `BatchId` đã xuất (khi hàng còn nguyên vẹn) và tự động cập nhật tiền hoàn trả vào ca đang mở.

5. **Thống kê Doanh thu, Lãi gộp & Xuất CSV (`ReportReturnView` — Tab Thống kê)**
   - Thống kê theo khoảng ngày: Doanh thu gộp, Tiền hoàn trả, Doanh thu thuần, Giá vốn lịch sử (`COGS`) và **Lợi nhuận gộp ròng**.
   - Phân tích Top 10 sản phẩm bán chạy và xuất dữ liệu ra tệp **CSV (UTF-8 BOM)** hiển thị chuẩn tiếng Việt trên Microsoft Excel.

---

## 🛠️ Công nghệ & Kiến trúc

- **Ngôn ngữ & Runtime:** C# / .NET 10 SDK
- **Giao diện:** Avalonia UI 12.x (`FluentTheme`, `Avalonia.Controls.DataGrid`)
- **Kiến trúc:** MVVM (`CommunityToolkit.Mvvm` với `[ObservableProperty]` và `[RelayCommand]`) kết hợp 3-Layer (`Views` → `ViewModels` → `Services` → `Repositories`)
- **Cơ sở dữ liệu:** SQLite 3 (`Microsoft.Data.Sqlite` + `Dapper`)
- **Thư viện & Tiện ích:**
  - `System.Security.Cryptography`: băm mật khẩu an toàn với PBKDF2 / SHA-256 kèm Salt ngẫu nhiên.
  - `QRCoder`: tạo mã VietQR động hiển thị trực tiếp dưới dạng `Bitmap` trên Avalonia.
  - `System.Text.Encoding.UTF8`: xuất báo cáo CSV có BOM tương thích Excel.
---
## 📂 Cấu trúc dự án (dự kiến)

```text
PharmacyM/
├── App.axaml / App.axaml.cs     # Cấu hình FluentTheme & Dependency Injection
├── Program.cs                   # Entry point ứng dụng Avalonia
├── Resources/                   # Tài nguyên giao diện
│   ├── Assets/                  # Icons, hình ảnh
│   └── Styles/                  # Styles, theme dùng chung
├── Data/                        # Kết nối SQLite, khởi tạo DB, dữ liệu mẫu
├── Models/                      # Các Entity
├── DTOs/                        # Đối tượng truyền dữ liệu giữa UI và Service
├── Repositories/                # Truy vấn dữ liệu (Dapper)
├── Services/                    # FefoService, InteractionChecker, TaxRounding, VietQr, Backup...
├── ViewModels/                  # MainWindowVM, DashboardVM, InventoryVM, PosSalesVM, ReportReturnVM
└── Views/                       # MainWindow, 4 View chính & 3 Modal Dialogs
```
---

## 📌 Các thông tin tiếp theo về dự án sẽ được cập nhật sau