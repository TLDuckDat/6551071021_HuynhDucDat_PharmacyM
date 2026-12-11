using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

/// <summary>ViewModel cho hộp thoại Nhập kho theo Lô mới (FR-02.03, UC-02, BR-07)</summary>
public partial class BatchImportViewModel : ViewModelBase
{
    private readonly MedicineRepository? _medicineRepository;
    private readonly TaxRoundingService? _taxRoundingService;

    public ObservableCollection<Medicine> Medicines { get; } = new();
    public ObservableCollection<MedicineUnit> AvailableUnits { get; } = new();

    [ObservableProperty]
    private Medicine? _selectedMedicine;

    [ObservableProperty]
    private MedicineUnit? _selectedImportUnit;

    [ObservableProperty]
    private string _batchNumber = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? _expiryDate = new DateTimeOffset(DateTime.Today.AddMonths(12));

    [ObservableProperty]
    private string _importQtyInput = "1";

    [ObservableProperty]
    private string _importPriceInput = string.Empty;

    [ObservableProperty]
    private string _supplierName = string.Empty;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);
    public string ResultMessage { get; private set; } = string.Empty;

    public string ConversionPreviewText
    {
        get
        {
            if (SelectedMedicine is null || SelectedImportUnit is null)
                return "Chọn thuốc và đơn vị nhập để xem quy đổi tồn cơ sở & giá vốn chuẩn.";

            int.TryParse(ImportQtyInput.Trim(), out int qty);
            var cleanedPrice = ImportPriceInput.Replace(".", "").Replace(",", "").Trim();
            long.TryParse(cleanedPrice, out long price);

            int qtyBase = Math.Max(0, qty) * SelectedImportUnit.ConversionRate;
            long cost100 = _taxRoundingService?.CalculateImportPricePerBase100(price, SelectedImportUnit.ConversionRate)
                           ?? (SelectedImportUnit.ConversionRate > 0 ? (long)Math.Round(price * 100.0 / SelectedImportUnit.ConversionRate) : 0);
            decimal costPerBase = cost100 / 100m;

            return $"Quy đổi nhập: {qtyBase:N0} {SelectedMedicine.BaseUnitName}  •  Giá vốn chuẩn: {costPerBase:N2} ₫ / {SelectedMedicine.BaseUnitName}";
        }
    }

    public event Action<bool>? CloseRequested;

    public BatchImportViewModel()
    {
    }

    public BatchImportViewModel(MedicineRepository medicineRepository, TaxRoundingService taxRoundingService)
    {
        _medicineRepository = medicineRepository;
        _taxRoundingService = taxRoundingService;
    }

    public async Task InitializeAsync(int? preselectedMedicineId = null)
    {
        if (_medicineRepository is null) return;

        var meds = (await _medicineRepository.SearchAsync()).ToList();
        Medicines.Clear();
        foreach (var m in meds) Medicines.Add(m);

        SelectedMedicine = preselectedMedicineId.HasValue
            ? Medicines.FirstOrDefault(m => m.Id == preselectedMedicineId.Value) ?? Medicines.FirstOrDefault()
            : Medicines.FirstOrDefault();

        await LoadUnitsForSelectedMedicineAsync();
    }

    partial void OnSelectedMedicineChanged(Medicine? value)
    {
        _ = LoadUnitsForSelectedMedicineAsync();
        OnPropertyChanged(nameof(ConversionPreviewText));
    }

    partial void OnSelectedImportUnitChanged(MedicineUnit? value) => OnPropertyChanged(nameof(ConversionPreviewText));
    partial void OnImportQtyInputChanged(string value) => OnPropertyChanged(nameof(ConversionPreviewText));
    partial void OnImportPriceInputChanged(string value) => OnPropertyChanged(nameof(ConversionPreviewText));
    partial void OnValidationMessageChanged(string value) => OnPropertyChanged(nameof(HasValidationMessage));

    private async Task LoadUnitsForSelectedMedicineAsync()
    {
        AvailableUnits.Clear();
        if (_medicineRepository is null || SelectedMedicine is null) return;

        var units = (await _medicineRepository.GetUnitsByMedicineIdAsync(SelectedMedicine.Id))
            .OrderByDescending(u => u.ConversionRate)
            .ToList();

        foreach (var u in units) AvailableUnits.Add(u);
        SelectedImportUnit = AvailableUnits.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveBatchAsync()
    {
        if (IsBusy || _medicineRepository is null || _taxRoundingService is null) return;

        if (SelectedMedicine is null || SelectedImportUnit is null)
        {
            ValidationMessage = "Vui lòng chọn thuốc và đơn vị tính nhập kho.";
            return;
        }

        var batchNo = BatchNumber.Trim();
        var supplier = SupplierName.Trim();
        if (string.IsNullOrWhiteSpace(batchNo) || string.IsNullOrWhiteSpace(supplier))
        {
            ValidationMessage = "Vui lòng nhập đầy đủ Số lô và Tên nhà cung cấp.";
            return;
        }

        if (ExpiryDate is null || ExpiryDate.Value.Date <= DateTime.Today)
        {
            ValidationMessage = "Hạn sử dụng của lô nhập mới phải lớn hơn ngày hiện tại.";
            return;
        }

        if (!int.TryParse(ImportQtyInput.Trim(), out int importQty) || importQty <= 0)
        {
            ValidationMessage = "Số lượng nhập phải là số nguyên dương.";
            return;
        }

        var cleanedPrice = ImportPriceInput.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleanedPrice, out long importPricePerUnit) || importPricePerUnit < 0)
        {
            ValidationMessage = "Đơn giá nhập không hợp lệ.";
            return;
        }

        IsBusy = true;
        ValidationMessage = string.Empty;
        try
        {
            if (await _medicineRepository.BatchExistsAsync(SelectedMedicine.Id, batchNo))
            {
                ValidationMessage = $"Số lô '{batchNo}' đã tồn tại cho thuốc {SelectedMedicine.Name}.";
                return;
            }

            int qtyBase = importQty * SelectedImportUnit.ConversionRate;
            long importPricePerBase100 = _taxRoundingService.CalculateImportPricePerBase100(
                importPricePerUnit,
                SelectedImportUnit.ConversionRate);

            await _medicineRepository.InsertBatchAsync(new MedicineBatch
            {
                MedicineId = SelectedMedicine.Id,
                BatchNumber = batchNo,
                ExpiryDate = ExpiryDate.Value.Date.ToString("yyyy-MM-dd"),
                ImportPricePerBase100 = importPricePerBase100,
                QuantityBase = qtyBase,
                Status = "Active",
                SupplierName = supplier,
                ImportedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                Version = 1
            });

            ResultMessage = $"Đã nhập lô {batchNo} ({qtyBase:N0} {SelectedMedicine.BaseUnitName}) cho {SelectedMedicine.Name}.";
            CloseRequested?.Invoke(true);
        }
        catch (Exception ex)
        {
            ValidationMessage = ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                ? $"Số lô '{batchNo}' đã tồn tại cho thuốc này."
                : $"Lỗi lưu phiếu nhập lô: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(false);
    }
}
