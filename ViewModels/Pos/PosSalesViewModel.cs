using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class PosSalesViewModel : ViewModelBase
{
    private readonly MedicineRepository? _medicineRepository;
    private readonly FefoService? _fefoService;
    private readonly InteractionCheckerService? _interactionChecker;
    private readonly TaxRoundingService? _taxRoundingService;
    private readonly VietQrService? _vietQrService;
    private readonly CheckoutService? _checkoutService;
    private readonly StockDisplayFormatter? _stockFormatter;
    private readonly UserSession? _userSession;

    // Bộ đệm danh mục phục vụ tìm kiếm < 100ms và cập nhật lại sau mỗi giao dịch
    private List<Medicine> _cachedMedicines = new();
    private Dictionary<int, List<MedicineUnit>> _cachedUnitsByMed = new();
    private Dictionary<int, List<MedicineBatch>> _cachedBatchesByMed = new();
    private string? _prescriptionSourceFilePath;

    public ObservableCollection<PosCartItemViewModel> CartItems { get; } = new();
    public ObservableCollection<PosSearchResultItemViewModel> SearchResults { get; } = new();

    public bool HasSearchResults => SearchResults.Count > 0;

    [ObservableProperty]
    private string _barcodeOrSearchText = string.Empty;

    // Banner Cảnh báo Tương tác & Trùng hoạt chất (BR-05)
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

    // Khung Đơn thuốc ETC (BR-04)
    [ObservableProperty]
    private string _patientName = string.Empty;

    [ObservableProperty]
    private string _doctorName = string.Empty;

    [ObservableProperty]
    private Bitmap? _prescriptionThumbnail;

    [ObservableProperty]
    private string _prescriptionFileName = "Chưa đính kèm ảnh đơn thuốc";

    public bool HasPrescriptionBitmap => PrescriptionThumbnail is not null;
    public bool HasEtcInCart => CartItems.Any(x => x.IsEtc);

    // Phương thức thanh toán
    [ObservableProperty]
    private bool _isCashPayment = true;

    [ObservableProperty]
    private bool _isVietQrPayment;

    [ObservableProperty]
    private string _cashReceivedInput = string.Empty;

    [ObservableProperty]
    private Bitmap? _vietQrBitmap;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _posStatusMessage = "Sẵn sàng quét mã vạch (EAN-13) hoặc nhấn F2 để tìm tên thuốc / hoạt chất.";

    public string VietQrAccountSummary => _vietQrService is null
        ? "Vietcombank • 1023686467 • HUYNH DUC DAT"
        : $"{_vietQrService.BankName} • {_vietQrService.AccountNumber} • {_vietQrService.AccountHolderName}";

    // Tổng hợp tài chính & thuế hỗn hợp (BR-06)
    public long TotalPreTax => CartItems.Sum(x => x.PreTaxAmount);
    public long Vat0Total => CartItems.Where(x => x.VatRate == 0).Sum(x => x.VatAmount);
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
    }

    public PosSalesViewModel(
        MedicineRepository medicineRepository,
        FefoService fefoService,
        InteractionCheckerService interactionChecker,
        TaxRoundingService taxRoundingService,
        VietQrService vietQrService,
        CheckoutService checkoutService,
        StockDisplayFormatter stockFormatter,
        UserSession userSession)
    {
        _medicineRepository = medicineRepository;
        _fefoService = fefoService;
        _interactionChecker = interactionChecker;
        _taxRoundingService = taxRoundingService;
        _vietQrService = vietQrService;
        _checkoutService = checkoutService;
        _stockFormatter = stockFormatter;
        _userSession = userSession;
    }

    /// <summary>Nạp lại danh mục thuốc, đơn vị tính và tồn kho khả dụng mới nhất từ SQLite</summary>
    public override async Task LoadAsync()
    {
        if (_medicineRepository is null) return;

        try
        {
            var todayIso = DateTime.Today.ToString("yyyy-MM-dd");
            _cachedMedicines = (await _medicineRepository.SearchAsync()).ToList();
            _cachedUnitsByMed = (await _medicineRepository.GetAllUnitsAsync())
                .GroupBy(u => u.MedicineId)
                .ToDictionary(g => g.Key, g => g.OrderBy(u => u.ConversionRate).ToList());

            _cachedBatchesByMed = (await _medicineRepository.GetAllBatchesAsync())
                .Where(b => string.Equals(b.Status, "Active", StringComparison.OrdinalIgnoreCase)
                            && string.CompareOrdinal(b.ExpiryDate, todayIso) > 0
                            && b.QuantityBase > 0)
                .GroupBy(b => b.MedicineId)
                .ToDictionary(g => g.Key, g => g.OrderBy(b => b.ExpiryDate).ThenBy(b => b.Id).ToList());

            // Cập nhật lại lô khả dụng & FEFO preview cho các dòng đang có trong giỏ
            foreach (var cartItem in CartItems)
            {
                var batches = _cachedBatchesByMed.GetValueOrDefault(cartItem.MedicineId) ?? new List<MedicineBatch>();
                int totalAvail = batches.Sum(b => b.QuantityBase);
                foreach (var opt in cartItem.AvailableUnits)
                {
                    opt.AvailableUnits = opt.ConversionRate > 0 ? totalAvail / opt.ConversionRate : 0;
                }
                cartItem.SetCandidateBatches(batches);
            }

            UpdateSearchSuggestions();
            RecalculateCartState();
        }
        catch (Exception ex)
        {
            PosStatusMessage = $"⚠ Lỗi tải danh mục POS: {ex.Message}";
        }
    }

    partial void OnBarcodeOrSearchTextChanged(string value)
    {
        UpdateSearchSuggestions();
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

    private void UpdateSearchSuggestions()
    {
        SearchResults.Clear();
        var kw = BarcodeOrSearchText.Trim();
        if (string.IsNullOrWhiteSpace(kw) || _stockFormatter is null)
        {
            OnPropertyChanged(nameof(HasSearchResults));
            return;
        }

        var matched = _cachedMedicines
            .Where(m =>
                m.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || m.ActiveIngredient.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || m.Code.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (_cachedUnitsByMed.TryGetValue(m.Id, out var uList)
                    && uList.Any(u => !string.IsNullOrEmpty(u.Barcode) && u.Barcode.Contains(kw, StringComparison.OrdinalIgnoreCase))))
            .Take(8)
            .ToList();

        foreach (var med in matched)
        {
            var units = _cachedUnitsByMed.GetValueOrDefault(med.Id) ?? new List<MedicineUnit>();
            var batches = _cachedBatchesByMed.GetValueOrDefault(med.Id) ?? new List<MedicineBatch>();
            int availBase = batches.Sum(b => b.QuantityBase);
            var baseUnit = units.FirstOrDefault(u => u.IsBaseUnit) ?? units.FirstOrDefault();

            SearchResults.Add(new PosSearchResultItemViewModel(OnSelectSearchResult)
            {
                MedicineId = med.Id,
                Code = med.Code,
                Name = med.Name,
                ActiveIngredient = med.ActiveIngredient,
                Category = med.Category,
                VatRate = med.VatRate,
                AvailableBaseQty = availBase,
                FormattedStock = _stockFormatter.Format(availBase, med.BaseUnitName, units),
                BasePriceFormatted = baseUnit is not null ? $"{baseUnit.SalePrice:N0} ₫ / {baseUnit.UnitName}" : "--"
            });
        }

        OnPropertyChanged(nameof(HasSearchResults));
    }

    private void OnSelectSearchResult(PosSearchResultItemViewModel selected)
    {
        var med = _cachedMedicines.FirstOrDefault(m => m.Id == selected.MedicineId);
        if (med is not null)
        {
            AddMedicineToCart(med, preferredUnitId: null);
        }
        BarcodeOrSearchText = string.Empty;
        SearchResults.Clear();
        OnPropertyChanged(nameof(HasSearchResults));
    }

    public void ClearSearchOrSelection()
    {
        BarcodeOrSearchText = string.Empty;
        SearchResults.Clear();
        OnPropertyChanged(nameof(HasSearchResults));
    }

    public void SetPrescriptionImageFromPath(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                _prescriptionSourceFilePath = filePath;
                PrescriptionThumbnail = new Bitmap(filePath);
                PrescriptionFileName = Path.GetFileName(filePath);
                PosStatusMessage = $"✓ Đã đính kèm ảnh đơn thuốc ETC: {PrescriptionFileName}";
            }
        }
        catch (Exception ex)
        {
            PosStatusMessage = $"⚠ Không đọc được tệp ảnh: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task QuickScanOrAddAsync()
    {
        var q = BarcodeOrSearchText.Trim();
        if (string.IsNullOrEmpty(q))
        {
            PosStatusMessage = "Vui lòng quét mã vạch hoặc nhập tên thuốc / hoạt chất.";
            return;
        }

        if (_medicineRepository is null) return;

        // 1. Ưu tiên khớp chính xác mã vạch Barcode để tự chọn đúng ĐVT (Hộp/Vỉ/Viên)
        var barcodeMatch = await _medicineRepository.GetUnitWithMedicineByBarcodeAsync(q);
        if (barcodeMatch is not null)
        {
            AddMedicineToCart(barcodeMatch.Value.Medicine, barcodeMatch.Value.Unit.Id);
            ClearSearchOrSelection();
            return;
        }

        // 2. Nếu không phải barcode chính xác, chọn kết quả đầu tiên trong gợi ý tìm kiếm
        if (SearchResults.Count > 0)
        {
            OnSelectSearchResult(SearchResults[0]);
            return;
        }

        PosStatusMessage = $"⚠ Không tìm thấy thuốc nào khớp với '{q}'.";
    }

    private void AddMedicineToCart(Medicine med, int? preferredUnitId)
    {
        if (_fefoService is null || _taxRoundingService is null) return;

        var units = _cachedUnitsByMed.GetValueOrDefault(med.Id) ?? new List<MedicineUnit>();
        var batches = _cachedBatchesByMed.GetValueOrDefault(med.Id) ?? new List<MedicineBatch>();
        int totalAvailBase = batches.Sum(b => b.QuantityBase);

        if (units.Count == 0)
        {
            PosStatusMessage = $"⚠ Thuốc {med.Name} chưa được cấu hình đơn vị tính bán lẻ.";
            return;
        }

        if (totalAvailBase <= 0)
        {
            PosStatusMessage = $"⚠ {med.Name} hiện hết tồn kho khả dụng (lô hết hạn hoặc đang biệt trữ không được xuất bán).";
            return;
        }

        var chosenUnit = preferredUnitId.HasValue
            ? units.FirstOrDefault(u => u.Id == preferredUnitId.Value) ?? units[0]
            : units.FirstOrDefault(u => u.IsBaseUnit) ?? units[0];

        // Kiểm tra xem đã có dòng cùng thuốc & cùng ĐVT trong giỏ hay chưa
        var existingRow = CartItems.FirstOrDefault(c => c.MedicineId == med.Id && c.SelectedUnit?.UnitId == chosenUnit.Id);
        if (existingRow is not null)
        {
            int nextBaseNeeded = (existingRow.Quantity + 1) * chosenUnit.ConversionRate;
            if (nextBaseNeeded > totalAvailBase)
            {
                PosStatusMessage = $"⚠ {med.Name} không đủ tồn khả dụng (chỉ còn {totalAvailBase:N0} {med.BaseUnitName}).";
                return;
            }

            existingRow.Quantity++;
            PosStatusMessage = $"✓ Đã tăng số lượng {med.Name} ({chosenUnit.UnitName}) lên {existingRow.Quantity}.";
            return;
        }

        if (chosenUnit.ConversionRate > totalAvailBase)
        {
            // Nếu ĐVT chọn lớn hơn tồn hiện có, tự lùi về đơn vị cơ sở nếu bán được
            var fallbackBase = units.FirstOrDefault(u => u.IsBaseUnit && u.ConversionRate <= totalAvailBase);
            if (fallbackBase is null)
            {
                PosStatusMessage = $"⚠ {med.Name} không đủ tồn cho đơn vị '{chosenUnit.UnitName}' (còn {totalAvailBase:N0} {med.BaseUnitName}).";
                return;
            }
            chosenUnit = fallbackBase;
        }

        var rowVm = new PosCartItemViewModel(RecalculateCartState, RemoveCartItem, _fefoService, _taxRoundingService)
        {
            MedicineId = med.Id,
            MedicineCode = med.Code,
            MedicineName = med.Name,
            ActiveIngredient = med.ActiveIngredient,
            Category = med.Category,
            VatRate = med.VatRate,
            BaseUnitName = med.BaseUnitName
        };

        foreach (var u in units)
        {
            rowVm.AvailableUnits.Add(new PosUnitOption
            {
                UnitId = u.Id,
                UnitName = u.UnitName,
                ConversionRate = u.ConversionRate,
                UnitPrice = u.SalePrice,
                AvailableUnits = u.ConversionRate > 0 ? totalAvailBase / u.ConversionRate : 0
            });
        }

        rowVm.SelectedUnit = rowVm.AvailableUnits.FirstOrDefault(o => o.UnitId == chosenUnit.Id)
                             ?? rowVm.AvailableUnits.FirstOrDefault();
        rowVm.SetCandidateBatches(batches);

        CartItems.Add(rowVm);
        IsInteractionDismissed = false;
        RecalculateCartState();
        PosStatusMessage = $"✓ Đã thêm {med.Name} ({chosenUnit.UnitName}) vào giỏ — {rowVm.FefoBatchPreview}";
    }

    [RelayCommand]
    private void AcknowledgeInteraction()
    {
        IsInteractionDismissed = true;
        OnPropertyChanged(nameof(ShowInteractionBanner));
        PosStatusMessage = "✓ Dược sĩ đã xác nhận tư vấn cảnh báo tương tác thuốc cho bệnh nhân.";
    }

    [RelayCommand]
    private void SelectPrescriptionImage()
    {
        RequestPickPrescriptionImage?.Invoke();
    }

    [RelayCommand]
    private async Task CheckoutAndPrintAsync()
    {
        if (IsBusy || _checkoutService is null) return;

        if (CartItems.Count == 0)
        {
            PosStatusMessage = "⚠ Giỏ hàng đang trống! Vui lòng thêm thuốc trước khi thanh toán.";
            return;
        }

        // Kiểm tra tổng tồn từng mặt hàng (kể cả khi cùng 1 thuốc xuất hiện nhiều dòng với ĐVT khác nhau)
        foreach (var grp in CartItems.GroupBy(c => c.MedicineId))
        {
            int totalNeeded = grp.Sum(x => x.TotalBaseQty);
            int totalAvail = (_cachedBatchesByMed.GetValueOrDefault(grp.Key) ?? new List<MedicineBatch>()).Sum(b => b.QuantityBase);
            if (totalNeeded > totalAvail)
            {
                var first = grp.First();
                PosStatusMessage = $"⚠ {first.MedicineName} vượt quá tồn kho khả dụng (cần {totalNeeded:N0}, còn {totalAvail:N0} {first.BaseUnitName}).";
                return;
            }
        }

        if (HasEtcInCart && (string.IsNullOrWhiteSpace(PatientName) || string.IsNullOrWhiteSpace(DoctorName)))
        {
            PosStatusMessage = "⚠ Giỏ hàng có thuốc kê đơn (ETC): bắt buộc nhập Tên bệnh nhân và Bác sĩ kê đơn!";
            return;
        }

        if (IsCashPayment && ParsedCashReceived < GrandTotal)
        {
            PosStatusMessage = $"⚠ Tiền khách đưa ({ParsedCashReceived:N0} ₫) chưa đủ thanh toán hóa đơn ({GrandTotalFormatted}).";
            return;
        }

        if (_userSession?.CurrentUser is null)
        {
            PosStatusMessage = "⚠ Phiên đăng nhập không hợp lệ.";
            return;
        }

        IsBusy = true;
        try
        {
            // Chụp phiên bản (Version) các lô từ ảnh preview để kích hoạt Optimistic Lock BR-08
            var expectedVersions = new Dictionary<int, int>();
            foreach (var item in CartItems)
            {
                foreach (var slice in item.CurrentAllocation.Slices)
                {
                    expectedVersions.TryAdd(slice.BatchId, slice.BatchVersion);
                }
            }

            var request = new CheckoutRequestDto
            {
                CashierId = _userSession.CurrentUser.Id,
                CashierName = _userSession.CurrentUser.FullName,
                CustomerName = HasEtcInCart ? PatientName.Trim() : (string.IsNullOrWhiteSpace(PatientName) ? null : PatientName.Trim()),
                DoctorName = HasEtcInCart ? DoctorName.Trim() : null,
                SourcePrescriptionImagePath = HasEtcInCart ? _prescriptionSourceFilePath : null,
                PaymentMethod = IsVietQrPayment ? "Transfer" : "Cash",
                CashReceived = IsVietQrPayment ? GrandTotal : ParsedCashReceived,
                Lines = CartItems.Select(c => new CheckoutCartLineDto
                {
                    MedicineId = c.MedicineId,
                    MedicineName = c.MedicineName,
                    Category = c.Category,
                    VatRate = c.VatRate,
                    BaseUnitName = c.BaseUnitName,
                    UnitId = c.SelectedUnit?.UnitId ?? 0,
                    UnitName = c.SelectedUnit?.UnitName ?? c.BaseUnitName,
                    ConversionRate = c.SelectedUnit?.ConversionRate ?? 1,
                    Quantity = c.Quantity,
                    UnitSalePrice = c.UnitPrice
                }).ToList()
            };

            var result = await _checkoutService.ProcessCheckoutAsync(request, expectedVersions);
            if (!result.IsSuccess || result.CreatedInvoice is null)
            {
                PosStatusMessage = $"⚠ {result.ErrorMessage}";
                if (result.IsConcurrencyConflict)
                {
                    await LoadAsync();
                }
                return;
            }

            var receiptVm = BuildReceiptPreview(result, _userSession.CurrentUser.FullName);

            // Reset giỏ hàng sau khi giao dịch COMMIT thành công
            CartItems.Clear();
            PatientName = string.Empty;
            DoctorName = string.Empty;
            PrescriptionThumbnail = null;
            _prescriptionSourceFilePath = null;
            PrescriptionFileName = "Chưa đính kèm ảnh đơn thuốc";
            CashReceivedInput = string.Empty;
            IsInteractionDismissed = false;

            await LoadAsync();
            PosStatusMessage = $"✓ Thanh toán thành công HĐ {result.CreatedInvoice.InvoiceCode} ({result.CreatedInvoice.TotalAmount:N0} ₫) — đã trừ tồn kho FEFO.";
            RequestOpenReceiptPreview?.Invoke(receiptVm);
        }
        catch (Exception ex)
        {
            PosStatusMessage = $"⚠ Lỗi thanh toán: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static ReceiptPreviewViewModel BuildReceiptPreview(CheckoutResultDto result, string cashierName)
    {
        var inv = result.CreatedInvoice!;
        var vm = new ReceiptPreviewViewModel
        {
            PharmacyName = "NHÀ THUỐC CHUẨN GPP PHARMACYM",
            PharmacyAddress = "Hệ thống quản lý nhà thuốc GPP — Hóa đơn bán lẻ",
            InvoiceCode = inv.InvoiceCode,
            CreatedAt = inv.CreatedAt.Replace('T', ' '),
            CashierName = cashierName,
            CustomerName = string.IsNullOrWhiteSpace(inv.CustomerName) ? "Khách mua lẻ" : inv.CustomerName,
            DoctorInfo = inv.DoctorName ?? string.Empty,
            PaymentMethod = inv.PaymentMethod == "Transfer" ? "Chuyển khoản VietQR (Vietcombank)" : "Tiền mặt",
            TotalPreTax = inv.TotalPreTax,
            TotalVat = inv.TotalVat,
            GrandTotal = inv.TotalAmount,
            CashReceived = inv.CashReceived,
            ChangeAmount = result.ChangeAmount
        };

        foreach (var line in result.ReceiptLines)
        {
            vm.Items.Add(new ReceiptLineItem
            {
                MedicineName = line.MedicineName,
                UnitName = line.UnitName,
                Quantity = line.QtySold,
                BatchInfo = $"Lô {line.BatchNumber} (HSD {line.ExpiryDate})",
                VatRate = line.VatRate,
                UnitPrice = line.UnitPrice,
                LineTotal = line.FinalAmount
            });
        }

        foreach (var rate in new[] { 0, 5, 8, 10 })
        {
            var group = result.ReceiptLines.Where(x => x.VatRate == rate).ToList();
            if (group.Count == 0) continue;
            vm.VatSummaryRows.Add(new ReceiptVatSummaryRow
            {
                VatGroupLabel = $"Thuế GTGT {rate}%",
                PreTaxAmount = group.Sum(x => x.PreTaxAmount),
                VatAmount = group.Sum(x => x.VatAmount),
                SubTotal = group.Sum(x => x.FinalAmount)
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
        OnPropertyChanged(nameof(HasEtcInCart));
        OnPropertyChanged(nameof(TotalPreTax));
        OnPropertyChanged(nameof(Vat0Total));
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

        _ = EvaluateInteractionsAsync();
    }

    private async Task EvaluateInteractionsAsync()
    {
        if (_interactionChecker is null || CartItems.Count < 2)
        {
            InteractionTitle = string.Empty;
            InteractionMessage = string.Empty;
            NotifyInteractionUi();
            return;
        }

        try
        {
            var medInfos = CartItems
                .Select(c => new InteractionCheckerService.CartMedicineInfo(c.MedicineId, c.MedicineName, c.ActiveIngredient))
                .ToList();

            var warnings = await _interactionChecker.CheckCartAsync(medInfos);
            if (warnings.Count == 0)
            {
                InteractionTitle = string.Empty;
                InteractionMessage = string.Empty;
            }
            else
            {
                IsMajorInteraction = warnings.Any(w => string.Equals(w.Severity, "Major", StringComparison.OrdinalIgnoreCase));
                InteractionTitle = warnings.Count == 1
                    ? $"⚠ {warnings[0].Title}"
                    : $"⚠ PHÁT HIỆN {warnings.Count} CẢNH BÁO TƯƠNG TÁC / TRÙNG HOẠT CHẤT";
                InteractionMessage = string.Join("\n", warnings.Select(w => $"• {w.Message}"));
            }

            NotifyInteractionUi();
        }
        catch
        {
            // Bỏ qua lỗi kiểm tra tương tác nền
        }
    }

    private void NotifyInteractionUi()
    {
        OnPropertyChanged(nameof(ShowInteractionBanner));
        OnPropertyChanged(nameof(InteractionBannerBg));
        OnPropertyChanged(nameof(InteractionBannerBorder));
        OnPropertyChanged(nameof(InteractionBannerFg));
    }

    private void RegenerateVietQr()
    {
        if (_vietQrService is null || GrandTotal <= 0)
        {
            VietQrBitmap = null;
            return;
        }

        try
        {
            var transferInfo = $"PHARMACYM {DateTime.Now:yyyyMMddHHmm}";
            VietQrBitmap = _vietQrService.GenerateQrBitmap(GrandTotal, transferInfo);
        }
        catch
        {
            VietQrBitmap = null;
        }
    }
}
