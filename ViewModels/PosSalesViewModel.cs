using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QRCoder;

namespace PharmacyManagement.ViewModels;

public class PosUnitOption
{
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public int ConversionRate { get; set; } = 1;
    public long UnitPrice { get; set; }

    public override string ToString() => $"{UnitName} ({UnitPrice:N0}₫)";
}

public partial class PosCartItemViewModel : ObservableObject
{
    private readonly Action _onCartChanged;
    private readonly Action<PosCartItemViewModel> _onRemove;

    public PosCartItemViewModel(Action onCartChanged, Action<PosCartItemViewModel> onRemove)
    {
        _onCartChanged = onCartChanged;
        _onRemove = onRemove;
    }

    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string ActiveIngredient { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int VatRate { get; set; } = 5;
    public string BaseUnitName { get; set; } = "Viên";

    // Mock FEFO batch pool for realistic split preview
    public string PrimaryBatchNo { get; set; } = "B2501";
    public int PrimaryBatchAvailBase { get; set; } = 14;
    public string PrimaryBatchExp { get; set; } = "01/2027";
    public string SecondaryBatchNo { get; set; } = "B2506";
    public string SecondaryBatchExp { get; set; } = "10/2027";

    public ObservableCollection<PosUnitOption> AvailableUnits { get; } = new();

    [ObservableProperty]
    private PosUnitOption? _selectedUnit;

    [ObservableProperty]
    private int _quantity = 1;

    public bool IsEtc => Category == "ETC";
    public bool IsOtc => Category == "OTC";
    public string VatDisplay => $"{VatRate}%";

    public int TotalBaseQty => Quantity * (SelectedUnit?.ConversionRate ?? 1);
    public long UnitPrice => SelectedUnit?.UnitPrice ?? 0;
    public long LineTotal => Quantity * UnitPrice;
    public long PreTaxAmount => (long)Math.Round(LineTotal / (1.0 + VatRate / 100.0));
    public long VatAmount => LineTotal - PreTaxAmount;

    public string LineTotalFormatted => $"{LineTotal:N0} ₫";

    public string FefoBatchPreview
    {
        get
        {
            int needBase = TotalBaseQty;
            if (needBase <= PrimaryBatchAvailBase)
            {
                return $"Lô {PrimaryBatchNo} ({needBase} {BaseUnitName} • HSD {PrimaryBatchExp})";
            }

            int fromSecond = needBase - PrimaryBatchAvailBase;
            return $"Tách FEFO: {PrimaryBatchNo} ({PrimaryBatchAvailBase} {BaseUnitName}) + {SecondaryBatchNo} ({fromSecond} {BaseUnitName})";
        }
    }

    partial void OnSelectedUnitChanged(PosUnitOption? value)
    {
        NotifyComputed();
        _onCartChanged();
    }

    partial void OnQuantityChanged(int value)
    {
        if (value < 1)
        {
            _quantity = 1;
            OnPropertyChanged(nameof(Quantity));
        }
        NotifyComputed();
        _onCartChanged();
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(TotalBaseQty));
        OnPropertyChanged(nameof(UnitPrice));
        OnPropertyChanged(nameof(LineTotal));
        OnPropertyChanged(nameof(PreTaxAmount));
        OnPropertyChanged(nameof(VatAmount));
        OnPropertyChanged(nameof(LineTotalFormatted));
        OnPropertyChanged(nameof(FefoBatchPreview));
    }

    [RelayCommand]
    private void IncreaseQty() => Quantity++;

    [RelayCommand]
    private void DecreaseQty()
    {
        if (Quantity > 1) Quantity--;
    }

    [RelayCommand]
    private void Remove() => _onRemove(this);
}

public partial class PosSalesViewModel : ViewModelBase
{
    public ObservableCollection<PosCartItemViewModel> CartItems { get; } = new();

    [ObservableProperty]
    private string _barcodeOrSearchText = string.Empty;

    // Drug Interaction Banner
    [ObservableProperty]
    private bool _isInteractionDismissed;

    [ObservableProperty]
    private string _interactionTitle = string.Empty;

    [ObservableProperty]
    private string _interactionMessage = string.Empty;

    [ObservableProperty]
    private bool _isMajorInteraction = true;

    public bool ShowInteractionBanner => !string.IsNullOrWhiteSpace(InteractionMessage) && !IsInteractionDismissed;

    public IBrush InteractionBannerBg => IsMajorInteraction
        ? SolidColorBrush.Parse("#FEF2F2")
        : SolidColorBrush.Parse("#FFFBEB");

    public IBrush InteractionBannerBorder => IsMajorInteraction
        ? SolidColorBrush.Parse("#FCA5A5")
        : SolidColorBrush.Parse("#FCD34D");

    public IBrush InteractionBannerFg => IsMajorInteraction
        ? SolidColorBrush.Parse("#991B1B")
        : SolidColorBrush.Parse("#92400E");

    // ETC Prescription Section
    [ObservableProperty]
    private string _patientName = "Nguyễn Hoàng Minh (NS: 1968)";

    [ObservableProperty]
    private string _doctorName = "BS.CKII Lê Quang Định — BV Chợ Rẫy";

    [ObservableProperty]
    private Bitmap? _prescriptionThumbnail;

    [ObservableProperty]
    private string _prescriptionFileName = "don_thuoc_tim_mach_0712.jpg (Đã đính kèm mẫu)";

    public bool HasPrescriptionBitmap => PrescriptionThumbnail is not null;
    public bool HasEtcInCart => CartItems.Any(x => x.IsEtc);

    // Payment Method
    [ObservableProperty]
    private bool _isCashPayment = true;

    [ObservableProperty]
    private bool _isVietQrPayment;

    [ObservableProperty]
    private string _cashReceivedInput = "500000";

    [ObservableProperty]
    private Bitmap? _vietQrBitmap;

    [ObservableProperty]
    private string _posStatusMessage = "Sẵn sàng quét mã vạch (EAN-13) hoặc tìm tên thuốc / hoạt chất.";

    // Totals
    public long TotalPreTax => CartItems.Sum(x => x.PreTaxAmount);
    public long Vat5Total => CartItems.Where(x => x.VatRate == 5).Sum(x => x.VatAmount);
    public long Vat8Total => CartItems.Where(x => x.VatRate == 8).Sum(x => x.VatAmount);
    public long Vat10Total => CartItems.Where(x => x.VatRate == 10).Sum(x => x.VatAmount);
    public long GrandTotal => CartItems.Sum(x => x.LineTotal);

    public string TotalPreTaxFormatted => $"{TotalPreTax:N0} ₫";
    public string Vat5Formatted => $"{Vat5Total:N0} ₫";
    public string Vat8Formatted => $"{Vat8Total:N0} ₫";
    public string Vat10Formatted => $"{Vat10Total:N0} ₫";
    public string GrandTotalFormatted => $"{GrandTotal:N0} ₫";

    public long ParsedCashReceived
    {
        get
        {
            var cleaned = CashReceivedInput.Replace(".", "").Replace(",", "").Trim();
            return long.TryParse(cleaned, out var val) ? val : 0;
        }
    }

    public long ChangeAmount => Math.Max(0, ParsedCashReceived - GrandTotal);
    public string ChangeAmountFormatted => ParsedCashReceived >= GrandTotal
        ? $"{ChangeAmount:N0} ₫"
        : $"Còn thiếu {(GrandTotal - ParsedCashReceived):N0} ₫";

    public event Action? RequestPickPrescriptionImage;
    public event Action<ReceiptPreviewViewModel>? RequestOpenReceiptPreview;

    public PosSalesViewModel()
    {
        SeedMockCart();
        RecalculateCartState();
        RegenerateVietQr();
    }

    partial void OnIsCashPaymentChanged(bool value)
    {
        if (value && IsVietQrPayment) IsVietQrPayment = false;
    }

    partial void OnIsVietQrPaymentChanged(bool value)
    {
        if (value && IsCashPayment) IsCashPayment = false;
        if (value) RegenerateVietQr();
    }

    partial void OnCashReceivedInputChanged(string value)
    {
        OnPropertyChanged(nameof(ParsedCashReceived));
        OnPropertyChanged(nameof(ChangeAmount));
        OnPropertyChanged(nameof(ChangeAmountFormatted));
    }

    partial void OnPrescriptionThumbnailChanged(Bitmap? value)
    {
        OnPropertyChanged(nameof(HasPrescriptionBitmap));
    }

    public void SetPrescriptionImageFromPath(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                PrescriptionThumbnail = new Bitmap(filePath);
                PrescriptionFileName = Path.GetFileName(filePath);
                PosStatusMessage = $"Đã tải ảnh đơn thuốc ETC: {PrescriptionFileName}";
            }
        }
        catch (Exception ex)
        {
            PosStatusMessage = $"Không đọc được tệp ảnh: {ex.Message}";
        }
    }

    [RelayCommand]
    private void QuickScanOrAdd()
    {
        var q = BarcodeOrSearchText.Trim();
        if (string.IsNullOrEmpty(q))
        {
            AddSamplePanadol();
            return;
        }

        if (q.Contains("ibu", StringComparison.OrdinalIgnoreCase))
        {
            AddSampleIbuprofen();
        }
        else if (q.Contains("lis", StringComparison.OrdinalIgnoreCase) || q.Contains("10", StringComparison.OrdinalIgnoreCase))
        {
            AddSampleListerine();
        }
        else
        {
            AddSamplePanadol();
        }

        BarcodeOrSearchText = string.Empty;
    }

    [RelayCommand]
    private void AddSamplePanadol()
    {
        var existing = CartItems.FirstOrDefault(x => x.MedicineCode == "MED-001");
        if (existing is not null)
        {
            existing.Quantity++;
            PosStatusMessage = "Đã tăng số lượng Panadol Extra Đỏ trong giỏ hàng.";
            return;
        }

        var item = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 1,
            MedicineCode = "MED-001",
            MedicineName = "Panadol Extra Đỏ",
            ActiveIngredient = "Paracetamol 500mg, Caffeine 65mg",
            Category = "OTC",
            VatRate = 5,
            BaseUnitName = "Viên",
            PrimaryBatchNo = "P2411A",
            PrimaryBatchAvailBase = 12,
            PrimaryBatchExp = "04/2027",
            SecondaryBatchNo = "P2503B",
            SecondaryBatchExp = "01/2028",
            Quantity = 2
        };
        var uVi = new PosUnitOption { UnitId = 2, UnitName = "Vỉ", ConversionRate = 12, UnitPrice = 22_000 };
        item.AvailableUnits.Add(new PosUnitOption { UnitId = 1, UnitName = "Viên", ConversionRate = 1, UnitPrice = 2_000 });
        item.AvailableUnits.Add(uVi);
        item.AvailableUnits.Add(new PosUnitOption { UnitId = 3, UnitName = "Hộp", ConversionRate = 180, UnitPrice = 315_000 });
        item.SelectedUnit = uVi;

        CartItems.Add(item);
        RecalculateCartState();
        PosStatusMessage = "Đã thêm Panadol Extra Đỏ (tự động tách 2 lô theo FEFO).";
    }

    [RelayCommand]
    private void AddSampleIbuprofen()
    {
        var existing = CartItems.FirstOrDefault(x => x.MedicineCode == "MED-007");
        if (existing is not null)
        {
            existing.Quantity++;
            return;
        }

        var item = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 7,
            MedicineCode = "MED-007",
            MedicineName = "Ibuprofen 400mg Stada",
            ActiveIngredient = "Ibuprofen",
            Category = "OTC",
            VatRate = 5,
            BaseUnitName = "Viên",
            PrimaryBatchNo = "IBU2503",
            PrimaryBatchAvailBase = 100,
            PrimaryBatchExp = "03/2028",
            SecondaryBatchNo = "IBU2509",
            SecondaryBatchExp = "09/2028",
            Quantity = 1
        };
        var uVi = new PosUnitOption { UnitId = 71, UnitName = "Vỉ", ConversionRate = 10, UnitPrice = 15_000 };
        item.AvailableUnits.Add(new PosUnitOption { UnitId = 70, UnitName = "Viên", ConversionRate = 1, UnitPrice = 1_600 });
        item.AvailableUnits.Add(uVi);
        item.SelectedUnit = uVi;

        CartItems.Add(item);
        IsInteractionDismissed = false;
        RecalculateCartState();
        PosStatusMessage = "Đã thêm Ibuprofen 400mg — hệ thống phát hiện tương tác thuốc trong giỏ!";
    }

    [RelayCommand]
    private void AddSampleListerine()
    {
        var existing = CartItems.FirstOrDefault(x => x.MedicineCode == "MED-010");
        if (existing is not null)
        {
            existing.Quantity++;
            return;
        }

        var item = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 10,
            MedicineCode = "MED-010",
            MedicineName = "Nước súc miệng Listerine Cool Mint 250ml",
            ActiveIngredient = "Eucalyptol, Menthol, Thymol",
            Category = "OTC",
            VatRate = 10,
            BaseUnitName = "Chai",
            PrimaryBatchNo = "LS2502",
            PrimaryBatchAvailBase = 30,
            PrimaryBatchExp = "11/2028",
            SecondaryBatchNo = "LS2508",
            SecondaryBatchExp = "05/2029",
            Quantity = 1
        };
        var uChai = new PosUnitOption { UnitId = 101, UnitName = "Chai", ConversionRate = 1, UnitPrice = 66_000 };
        item.AvailableUnits.Add(uChai);
        item.SelectedUnit = uChai;

        CartItems.Add(item);
        RecalculateCartState();
        PosStatusMessage = "Đã thêm Listerine 250ml (VAT 10%).";
    }

    [RelayCommand]
    private void AcknowledgeInteraction()
    {
        IsInteractionDismissed = true;
        OnPropertyChanged(nameof(ShowInteractionBanner));
        PosStatusMessage = "Dược sĩ đã xác nhận tư vấn tương tác thuốc cho bệnh nhân.";
    }

    [RelayCommand]
    private void SelectPrescriptionImage()
    {
        if (RequestPickPrescriptionImage != null)
        {
            RequestPickPrescriptionImage.Invoke();
        }
        else
        {
            PrescriptionFileName = $"don_thuoc_BS_Dinh_{DateTime.Now:HHmmss}.png";
            PosStatusMessage = $"Đã chọn ảnh đơn thuốc: {PrescriptionFileName}";
        }
    }

    [RelayCommand]
    private void CheckoutAndPrint()
    {
        if (CartItems.Count == 0)
        {
            PosStatusMessage = "Giỏ hàng đang trống! Vui lòng thêm thuốc trước khi thanh toán.";
            return;
        }

        if (HasEtcInCart && (string.IsNullOrWhiteSpace(PatientName) || string.IsNullOrWhiteSpace(DoctorName)))
        {
            PosStatusMessage = "Giỏ hàng có thuốc kê đơn (ETC): bắt buộc nhập Tên bệnh nhân và Bác sĩ kê đơn!";
            return;
        }

        var receiptVm = BuildReceiptPreview();
        PosStatusMessage = $"Đã tạo hóa đơn {receiptVm.InvoiceCode} ({GrandTotalFormatted}) thành công!";
        RequestOpenReceiptPreview?.Invoke(receiptVm);
    }

    private ReceiptPreviewViewModel BuildReceiptPreview()
    {
        var vm = new ReceiptPreviewViewModel
        {
            InvoiceCode = $"HD-{DateTime.Now:yyyyMMdd-HHmmss}",
            CreatedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
            CustomerName = HasEtcInCart ? $"BN: {PatientName}" : "Khách mua lẻ",
            DoctorInfo = HasEtcInCart ? DoctorName : string.Empty,
            PaymentMethod = IsCashPayment ? "Tiền mặt" : "Chuyển khoản VietQR",
            TotalPreTax = TotalPreTax,
            TotalVat = Vat5Total + Vat8Total + Vat10Total,
            GrandTotal = GrandTotal,
            CashReceived = IsCashPayment ? Math.Max(GrandTotal, ParsedCashReceived) : GrandTotal,
            ChangeAmount = IsCashPayment ? ChangeAmount : 0
        };

        vm.Items.Clear();
        foreach (var c in CartItems)
        {
            vm.Items.Add(new ReceiptLineItem
            {
                MedicineName = c.MedicineName,
                UnitName = c.SelectedUnit?.UnitName ?? c.BaseUnitName,
                Quantity = c.Quantity,
                BatchInfo = c.FefoBatchPreview,
                VatRate = c.VatRate,
                UnitPrice = c.UnitPrice,
                LineTotal = c.LineTotal
            });
        }

        vm.VatSummaryRows.Clear();
        foreach (var rate in new[] { 5, 8, 10 })
        {
            var group = CartItems.Where(x => x.VatRate == rate).ToList();
            if (group.Count == 0) continue;
            vm.VatSummaryRows.Add(new ReceiptVatSummaryRow
            {
                VatGroupLabel = $"Thuế GTGT {rate}%",
                PreTaxAmount = group.Sum(x => x.PreTaxAmount),
                VatAmount = group.Sum(x => x.VatAmount),
                SubTotal = group.Sum(x => x.LineTotal)
            });
        }

        return vm;
    }

    private void RemoveCartItem(PosCartItemViewModel item)
    {
        CartItems.Remove(item);
        IsInteractionDismissed = false;
        RecalculateCartState();
    }

    private void RecalculateCartState()
    {
        EvaluateInteractions();

        OnPropertyChanged(nameof(HasEtcInCart));
        OnPropertyChanged(nameof(TotalPreTax));
        OnPropertyChanged(nameof(Vat5Total));
        OnPropertyChanged(nameof(Vat8Total));
        OnPropertyChanged(nameof(Vat10Total));
        OnPropertyChanged(nameof(GrandTotal));
        OnPropertyChanged(nameof(TotalPreTaxFormatted));
        OnPropertyChanged(nameof(Vat5Formatted));
        OnPropertyChanged(nameof(Vat8Formatted));
        OnPropertyChanged(nameof(Vat10Formatted));
        OnPropertyChanged(nameof(GrandTotalFormatted));
        OnPropertyChanged(nameof(ChangeAmount));
        OnPropertyChanged(nameof(ChangeAmountFormatted));

        if (IsVietQrPayment)
        {
            RegenerateVietQr();
        }
    }

    private void EvaluateInteractions()
    {
        var ingredients = string.Join(" | ", CartItems.Select(x => x.ActiveIngredient));

        if (ingredients.Contains("Warfarin", StringComparison.OrdinalIgnoreCase) &&
            ingredients.Contains("Aspirin", StringComparison.OrdinalIgnoreCase))
        {
            IsMajorInteraction = true;
            InteractionTitle = "CẢNH BÁO TƯƠNG TÁC NGHIÊM TRỌNG (MAJOR): Warfarin + Aspirin";
            InteractionMessage = "Phối hợp chống đông Warfarin và Aspirin làm tăng mạnh nguy cơ xuất huyết tiêu hóa/nội sọ. Kiểm tra kỹ đơn bác sĩ chuyên khoa trước khi cấp phát!";
        }
        else if (ingredients.Contains("Aspirin", StringComparison.OrdinalIgnoreCase) &&
                 ingredients.Contains("Ibuprofen", StringComparison.OrdinalIgnoreCase))
        {
            IsMajorInteraction = false;
            InteractionTitle = "CẢNH BÁO TƯƠNG TÁC TRUNG BÌNH (MODERATE): Aspirin + Ibuprofen";
            InteractionMessage = "Ibuprofen làm giảm hiệu lực chống kết tập tiểu cầu của Aspirin 81mg. Tư vấn dùng cách xa nhau hoặc đổi thuốc giảm đau Paracetamol.";
        }
        else
        {
            InteractionTitle = string.Empty;
            InteractionMessage = string.Empty;
        }

        OnPropertyChanged(nameof(ShowInteractionBanner));
        OnPropertyChanged(nameof(InteractionBannerBg));
        OnPropertyChanged(nameof(InteractionBannerBorder));
        OnPropertyChanged(nameof(InteractionBannerFg));
    }

    private void RegenerateVietQr()
    {
        try
        {
            string payload = $"VIETQR|MBBANK|0988123456|NHA THUOC PHARMACYM|AMOUNT={GrandTotal}|INFO=TT HOA DON POS";
            using var qrGenerator = new QRCodeGenerator();
            using var qrData = qrGenerator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
            var pngQr = new PngByteQRCode(qrData);
            byte[] pngBytes = pngQr.GetGraphic(8);
            using var ms = new MemoryStream(pngBytes);
            VietQrBitmap = new Bitmap(ms);
        }
        catch
        {
            VietQrBitmap = null;
        }
    }

    private void SeedMockCart()
    {
        // 1. Warfarin 5mg (ETC, VAT 5%)
        var c1 = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 5,
            MedicineCode = "MED-005",
            MedicineName = "Warfarin 5mg DHG",
            ActiveIngredient = "Warfarin sodium",
            Category = "ETC",
            VatRate = 5,
            BaseUnitName = "Viên",
            PrimaryBatchNo = "WF2504",
            PrimaryBatchAvailBase = 184,
            PrimaryBatchExp = "04/2028",
            SecondaryBatchNo = "WF2509",
            SecondaryBatchExp = "09/2028",
            Quantity = 2
        };
        var c1Vi = new PosUnitOption { UnitId = 13, UnitName = "Vỉ", ConversionRate = 10, UnitPrice = 34_000 };
        c1.AvailableUnits.Add(new PosUnitOption { UnitId = 12, UnitName = "Viên", ConversionRate = 1, UnitPrice = 3_500 });
        c1.AvailableUnits.Add(c1Vi);
        c1.AvailableUnits.Add(new PosUnitOption { UnitId = 14, UnitName = "Hộp", ConversionRate = 100, UnitPrice = 330_000 });
        c1.SelectedUnit = c1Vi;

        // 2. Aspirin 81mg (ETC, VAT 5% -> triggers Major interaction with Warfarin!)
        var c2 = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 3,
            MedicineCode = "MED-003",
            MedicineName = "Aspirin 81mg Stella",
            ActiveIngredient = "Aspirin",
            Category = "ETC",
            VatRate = 5,
            BaseUnitName = "Viên",
            PrimaryBatchNo = "ASP2412",
            PrimaryBatchAvailBase = 15,
            PrimaryBatchExp = "03/2027",
            SecondaryBatchNo = "ASP2502",
            SecondaryBatchExp = "02/2028",
            Quantity = 2
        };
        var c2Vi = new PosUnitOption { UnitId = 8, UnitName = "Vỉ", ConversionRate = 10, UnitPrice = 5_500 };
        c2.AvailableUnits.Add(new PosUnitOption { UnitId = 7, UnitName = "Viên", ConversionRate = 1, UnitPrice = 600 });
        c2.AvailableUnits.Add(c2Vi);
        c2.AvailableUnits.Add(new PosUnitOption { UnitId = 9, UnitName = "Hộp", ConversionRate = 100, UnitPrice = 52_000 });
        c2.SelectedUnit = c2Vi;

        // 3. Berocca Performance (OTC, VAT 8%)
        var c3 = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 4,
            MedicineCode = "MED-004",
            MedicineName = "Berocca Performance Cam",
            ActiveIngredient = "Vitamin B, Vitamin C, Kẽm",
            Category = "OTC",
            VatRate = 8,
            BaseUnitName = "Viên",
            PrimaryBatchNo = "BER2505",
            PrimaryBatchAvailBase = 60,
            PrimaryBatchExp = "05/2027",
            SecondaryBatchNo = "BER2510",
            SecondaryBatchExp = "10/2027",
            Quantity = 1
        };
        var c3Tuyp = new PosUnitOption { UnitId = 11, UnitName = "Tuýp", ConversionRate = 10, UnitPrice = 96_000 };
        c3.AvailableUnits.Add(new PosUnitOption { UnitId = 10, UnitName = "Viên", ConversionRate = 1, UnitPrice = 10_000 });
        c3.AvailableUnits.Add(c3Tuyp);
        c3.SelectedUnit = c3Tuyp;

        // 4. Listerine Cool Mint (OTC, VAT 10%)
        var c4 = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem)
        {
            MedicineId = 10,
            MedicineCode = "MED-010",
            MedicineName = "Nước súc miệng Listerine 250ml",
            ActiveIngredient = "Menthol, Thymol, Eucalyptol",
            Category = "OTC",
            VatRate = 10,
            BaseUnitName = "Chai",
            PrimaryBatchNo = "LS2502",
            PrimaryBatchAvailBase = 30,
            PrimaryBatchExp = "11/2028",
            SecondaryBatchNo = "LS2508",
            SecondaryBatchExp = "05/2029",
            Quantity = 1
        };
        var c4Chai = new PosUnitOption { UnitId = 101, UnitName = "Chai", ConversionRate = 1, UnitPrice = 66_000 };
        c4.AvailableUnits.Add(c4Chai);
        c4.SelectedUnit = c4Chai;

        CartItems.Add(c1);
        CartItems.Add(c2);
        CartItems.Add(c3);
        CartItems.Add(c4);
    }
}
