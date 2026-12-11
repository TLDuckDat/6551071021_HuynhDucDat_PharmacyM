# PharmacyM — Ứng dụng Quản lý Nhà thuốc Chuẩn GPP

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12.1.3-8B44AC?style=flat-square)
![SQLite](https://img.shields.io/badge/SQLite-WAL%20Mode-003B57?style=flat-square&logo=sqlite)
![Architecture](https://img.shields.io/badge/Architecture-MVVM%20%2B%203--Layer-0D9488?style=flat-square)

> **PharmacyM** là ứng dụng Desktop quản lý nhà thuốc bán lẻ độc lập chuẩn GPP, được xây dựng để giải quyết các bài toán nghiệp vụ đặc thù ngành Dược: **tồn kho đa đơn vị tính (Hộp/Vỉ/Viên)**, **tự động tách lô xuất bán theo FEFO**, **cảnh báo tương tác thuốc & trùng hoạt chất**, **kiểm soát đơn thuốc kê đơn (ETC)**, **bóc tách thuế GTGT hỗn hợp** và **đổi trả một phần hoàn đúng lô gốc**.

---

## 📖 Tổng quan dự án

### Bối cảnh & Bài toán
Khác với các cửa hàng bán lẻ thông thường, hoạt động tại nhà thuốc đòi hỏi độ chính xác cao về cả mặt tồn kho lẫn an toàn dược lý:
- **Quy cách đóng gói nhiều tầng:** Thuốc thường được nhập theo *Hộp*, nhưng khi bán lẻ lại xuất linh hoạt theo *Hộp*, *Vỉ* hoặc *Viên*, dễ gây sai lệch tồn kho và giá vốn nếu không chuẩn hóa về đơn vị cơ sở (`BaseUnit`).
- **Kiểm soát lô và hạn sử dụng:** Các lô thuốc khác nhau có hạn dùng khác nhau; cần ưu tiên xuất lô gần hạn trước (**FEFO — First Expired, First Out**), cảnh báo sớm thuốc cận date và chặn bán các lô quá hạn hoặc đang biệt trữ (`Quarantined`).
- **An toàn khi bán thuốc:** Cần phát hiện sớm các cặp hoạt chất tương tác bất lợi (`Moderate` / `Major`) trong cùng đơn hàng, đồng thời lưu thông tin bệnh nhân, bác sĩ kê đơn và hình ảnh đơn thuốc đối với nhóm thuốc kê đơn (**ETC**).
- **Tính toán thuế & đối soát tài chính:** Một hóa đơn có thể gồm nhiều mặt hàng với thuế suất GTGT khác nhau (`0%`, `5%`, `8%`, `10%`), đi kèm nhu cầu đổi trả một phần hoàn đúng lô gốc và đối soát quỹ tiền mặt theo ca trực.

### Mục tiêu của PharmacyM
- Cung cấp giải pháp quản lý nhà thuốc **độc lập, đóng gói gọn nhẹ**, chạy trực tiếp trên máy tính quầy mà không cần cài đặt Database Server phức tạp.
- Đảm bảo tính nhất quán dữ liệu cục bộ bằng **SQLite (WAL Mode)** kết hợp ràng buộc khóa ngoại (`PRAGMA foreign_keys = ON`) và khóa lạc quan (`Version`) chống bán âm kho.
- Tuân thủ kiến trúc **Avalonia MVVM sạch + 3-Layer** với **100% Compiled Bindings (`x:DataType`)**, tách bạch tuyệt đối giao diện (`Views`), trạng thái hiển thị (`ViewModels`), xử lý nghiệp vụ (`Services`) và truy cập dữ liệu (`Repositories`).

### Vai trò người dùng
- **Admin (Dược sĩ trưởng):** Quản lý danh mục thuốc, cấu hình đa đơn vị tính, nhập lô, chuyển biệt trữ, quản trị luật tương tác thuốc, phê duyệt đổi trả, xem báo cáo lãi gộp và sao lưu/khôi phục dữ liệu.
- **Cashier (Nhân viên thu ngân / Dược sĩ quầy):** Mở/chốt ca làm việc cá nhân, tra cứu thuốc, bán hàng tại quầy POS, ghi nhận đơn `ETC`, lập phiếu đổi trả và xem lịch sử hóa đơn.

---

## ✨ Tính năng & Hệ thống Màn hình

1. **Khung điều hướng & Hộp thoại Ca trực / Đăng nhập (`MainWindow`, `LoginDialog`, `ShiftDialog`)**
   - Sidebar trực quan hiển thị nhân viên đang trực, huy hiệu trạng thái ca thời gian thực (`● Ca #01: Đang mở`) và điều hướng mượt mà qua 4 phân hệ chính.
   - **Quản lý Mở ca / Chốt ca:** khai báo tiền mặt đầu ca; tự động tổng hợp doanh thu tiền mặt, chuyển khoản VietQR, tiền hoàn trả khi chốt ca; tự tính chênh lệch thực kiểm và bắt buộc giải trình nếu lệch quỹ.

2. **Màn hình 1 — Tổng quan & Cảnh báo Vận hành (`DashboardView`)**
   - 4 thẻ KPI theo ngày: *Doanh thu hôm nay*, *Số hóa đơn*, *Lô cận / hết hạn*, *Thuốc tồn thấp*.
   - Bảng **Cảnh báo Hạn dùng FEFO** phân tầng **3 mức màu**: Đỏ (hết hạn hoặc `< 30 ngày`), Cam (`30–89 ngày`), Vàng (`90–179 ngày`) kèm nút **Biệt trữ** khóa lô ngay lập tức.
   - Bảng **Thuốc dưới tồn tối thiểu** và cụm **Tác vụ nhanh** (*Mở / Chốt ca*, *Sao lưu CSDL `.db`*, *Khôi phục CSDL*).

3. **Màn hình 2 — Quản lý Kho Đa ĐVT & Lô thuốc (`InventoryView`)**
   - Tìm kiếm tức thời theo tên biệt dược, hoạt chất, mã thuốc và lọc theo phân loại (`Tất cả` / `OTC` / `ETC`).
   - Hiển thị tồn kho tách quy cách động (ví dụ: `2 Hộp, 4 Vỉ, 5 Viên`).
   - `TabControl` 3 tab chi tiết:
     - **Đơn vị tính & Giá bán:** quản lý hệ số quy đổi về đơn vị cơ sở, mã vạch Barcode và giá bán lẻ niêm yết.
     - **Danh sách Lô & Biệt trữ:** theo dõi số lô, hạn dùng, giá vốn cơ sở, nhà cung cấp, trạng thái (`Active` / `Quarantined` / `Expired`) và nút **Chuyển Biệt trữ**.
     - **Luật Tương tác thuốc:** tra cứu và bổ sung các cặp hoạt chất tương tác (`Major` / `Moderate`) cùng hướng dẫn lâm sàng.

4. **Màn hình 3 — Bán hàng tại quầy POS & Hóa đơn (`PosSalesView`, `ReceiptPreviewDialog`)**
   - Bố cục tối ưu thao tác quầy tỷ lệ `65* / 35*`: thanh quét mã vạch `EAN-13` / tìm kiếm lớn ở đầu trang.
   - **Banner Cảnh báo Tương tác thuốc:** tự động đối chiếu hoạt chất trong giỏ hàng và bật cảnh báo nổi bật (Đỏ cho `Major`, Cam cho `Moderate`).
   - **Giỏ hàng POS Đa ĐVT & Tách lô FEFO:** đổi đơn vị tính linh hoạt trên từng dòng, tăng/giảm số lượng và xem trước thông tin tách lô FEFO dự kiến.
   - **Kiểm soát Đơn thuốc `ETC`:** tự động hiển thị khung nhập *Tên bệnh nhân*, *Bác sĩ kê đơn* và đính kèm ảnh chụp đơn thuốc (có khung xem trước thumbnail) khi trong giỏ có thuốc kê đơn.
   - **Thuế GTGT hỗn hợp & Thanh toán:** bóc tách rõ VAT `5%`, `8%`, `10%`; hỗ trợ tính tiền thừa **Tiền mặt** hoặc sinh **mã QR chuyển khoản VietQR động** qua `QRCoder`; xem trước phiếu in bán lẻ chi tiết qua `ReceiptPreviewDialog`.

5. **Màn hình 4 — Lịch sử Hóa đơn, Đổi trả & Báo cáo Lãi gộp (`ReportReturnView`)**
   - **Tab Lịch sử Hóa đơn & Đổi trả:** tra cứu chứng từ bán lẻ, nhập số lượng trả từng dòng, tùy chọn **Hoàn lại kho** đúng lô gốc, nhập lý do đổi trả và tự tính tiền hoàn.
   - **Tab Thống kê Doanh thu & Lãi gộp:** lọc theo khoảng ngày (`Từ ngày` – `Đến ngày`), xuất báo cáo `.csv`, 4 thẻ chỉ số tài chính (*Doanh thu gộp*, *Giá vốn hàng bán*, *Tiền hoàn trả*, *Lợi nhuận gộp*) và bảng *Top thuốc bán chạy*.

---

## 🛠️ Công nghệ & Thư viện sử dụng

| Thành phần | Công nghệ / Gói NuGet | Phiên bản |
| :--- | :--- | :--- |
| **Runtime & SDK** | C# / .NET | `net10.0` |
| **UI Framework** | `Avalonia` + `Avalonia.Desktop` + `Avalonia.Themes.Fluent` | `12.1.3` |
| **DataGrid Control** | `Avalonia.Controls.DataGrid` | `12.1.2` |
| **MVVM Toolkit** | `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`) | `8.4.2` |
| **Dependency Injection** | `Microsoft.Extensions.DependencyInjection` | `11.0.0` |
| **Cơ sở dữ liệu & ORM** | `Microsoft.Data.Sqlite` (WAL Mode) + `Dapper` | `11.0.0` / `2.1.100` |
| **Bảo mật mật khẩu** | `BCrypt.Net-Next` | `4.2.0` |
| **Mã QR Thanh toán** | `QRCoder` (`PngByteQRCode` → Avalonia `Bitmap`, chuẩn EMVCo NAPAS 247) | `1.9.0` |
| **Nhập/Xuất Excel** | `ClosedXML` (đọc & xuất tệp mẫu `.xlsx` nhiều sheet) | `0.105.1` |

---

## 📂 Cấu trúc thư mục dự án

```text
PharmacyManagement/
├── App.axaml / App.axaml.cs          # Cấu hình FluentTheme, AppStyles & Dependency Injection
├── Program.cs                        # Entry point khởi chạy ứng dụng Avalonia Desktop
├── PharmacyManagement.csproj         # Cấu hình dự án .NET 10 & danh sách gói NuGet
├── Data/
│   ├── IDbConnectionFactory.cs       # Giao diện khởi tạo kết nối CSDL
│   ├── SqliteConnectionFactory.cs    # Cấu hình SQLite WAL, Foreign Keys & thư mục runtime
│   ├── DatabaseInitializer.cs        # Khởi tạo bảng & chỉ mục tự động khi mở ứng dụng
│   ├── SeedData.cs                   # Khởi tạo tài khoản quản trị mặc định (BCrypt)
│   └── Repositories/                 # Tầng truy vấn dữ liệu Dapper (User, Shift, Medicine, Invoice, Return...)
├── Models/                           # Các Entity ánh xạ bảng CSDL (Medicine, Batch, Unit, Invoice, CashShift...)
├── DTOs/                             # Đối tượng truyền dữ liệu giữa tầng Services và ViewModels
├── Services/                         # Tầng xử lý nghiệp vụ cốt lõi (FEFO, Interaction, VAT, Backup, Export...)
├── Resources/
│   ├── Assets/                       # Biểu tượng, tài nguyên tĩnh
│   └── Styles/
│       └── AppStyles.axaml           # Hệ thống màu sắc & Style tái sử dụng chuẩn Y tế / Nhà thuốc
├── ViewModels/                       # Tầng trạng thái & lệnh MVVM (MainWindowVM, 4 Page VMs, 3 Dialog VMs)
└── Views/
    ├── MainWindow.axaml(.cs)         # Cửa sổ chính gồm Sidebar điều hướng & vùng nội dung động
    ├── DashboardView.axaml(.cs)      # Màn hình Tổng quan & Cảnh báo hạn dùng / tồn thấp
    ├── InventoryView.axaml(.cs)      # Màn hình Quản lý Kho Đa ĐVT, Lô thuốc & Luật tương tác
    ├── PosSalesView.axaml(.cs)       # Màn hình Bán hàng POS, Đơn thuốc ETC & VietQR
    ├── ReportReturnView.axaml(.cs)   # Màn hình Lịch sử Hóa đơn, Đổi trả & Thống kê Lãi gộp
    └── Dialogs/                      # Các hộp thoại phụ (LoginDialog, ShiftDialog, ReceiptPreviewDialog)
```

---

## 🚀 Hướng dẫn Cài đặt & Khởi chạy

### Yêu cầu môi trường
- **.NET 10 SDK** trở lên (`dotnet --version` ≥ `10.0`)
- Hệ điều hành: Windows 10/11 (hoặc macOS / Linux hỗ trợ Avalonia Desktop)

### Các bước chạy dự án
```bash
# 1. Clone repository về máy
git clone https://github.com/TLDuckDat/6551071021_HuynhDucDat_PharmacyM.git
cd 6551071021_HuynhDucDat_PharmacyM

# 2. Khôi phục gói thư viện & biên dịch kiểm tra
dotnet restore
dotnet build

# 3. Khởi chạy ứng dụng
dotnet run
```

### Tài khoản mặc định & Nhập dữ liệu
- **Quản trị viên (Admin):** `admin` / `admin123`
- Ứng dụng **không tự động chèn dữ liệu mẫu (mock data)** thuốc/lô/luật tương tác. Bạn có thể tự nhập trực tiếp trên màn hình **Kho & lô thuốc** (`+ Thêm thuốc mới`, `+ Nhập lô mới`) hoặc sử dụng tính năng **Nhập từ Excel (`.xlsx`)**:
  1. Bấm **⬇ File mẫu Excel** trên thanh công cụ màn hình Kho để tải tệp mẫu chuẩn 4 sheet (`Medicines`, `MedicineUnits`, `MedicineBatches`, `DrugInteractions`) kèm sheet `HuongDan`.
  2. Điền dữ liệu vào 1 hoặc cả 4 sheet và bấm **⬆ Nhập Excel (.xlsx)** để nạp nguyên tử vào SQLite.

### Kiểm thử tự động & Đóng gói phát hành (Windows x64)
```bash
# Chạy toàn bộ bộ kiểm thử tự động (xUnit)
dotnet test PharmacyManagement.slnx

# Đóng gói bản độc lập 1 file chạy trực tiếp không cần cài .NET SDK
dotnet publish PharmacyManagement.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish_win64
```

---

## 📈 Tiến độ triển khai

- [x] **Giai đoạn 1 — Nền tảng CSDL & Tầng Data:** Thiết kế đầy đủ Models, cấu hình SQLite WAL Mode, `DatabaseInitializer`, `SeedData` và bộ `Repositories` với Dapper.
- [x] **Giai đoạn 2 — Hệ thống Giao diện & MVVM Scaffolding:** Xây dựng bộ `AppStyles.axaml` chuẩn Y tế, hoàn thiện `MainWindow`, 4 màn hình nghiệp vụ chính, 3 hộp thoại Modal và toàn bộ `ViewModels` (Compiled Bindings `0 Warnings, 0 Errors`).
- [x] **Giai đoạn 3 — Tích hợp Tầng Business Services, Excel Import & Kiểm thử:** Hoàn thiện toàn bộ nghiệp vụ FEFO nguyên tử (`BEGIN IMMEDIATE` + Optimistic Lock), kiểm tra tương tác thuốc, làm tròn 100đ & bóc tách ngược VAT, VietQR EMVCo (`Vietcombank 1023686467 — HUYNH DUC DAT`), đổi trả hoàn lô gốc & duyệt quá 48h, sao lưu nóng WAL, xuất CSV UTF-8 BOM, nhập dữ liệu từ Excel (`.xlsx`) bằng `ClosedXML` và bộ kiểm thử tự động `PharmacyManagement.Tests`.
