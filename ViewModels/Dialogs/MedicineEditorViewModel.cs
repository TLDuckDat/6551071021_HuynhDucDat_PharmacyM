using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;

namespace PharmacyManagement.ViewModels;

/// <summary>ViewModel cho hộp thoại Thêm mới hoặc Chỉnh sửa thông tin thuốc (FR-02.01)</summary>
public partial class MedicineEditorViewModel : ViewModelBase
{
    private readonly MedicineRepository? _medicineRepository;
    private int _editingMedicineId;

    public ObservableCollection<string> CategoryOptions { get; } = new() { "OTC", "ETC" };
    public ObservableCollection<int> VatRateOptions { get; } = new() { 0, 5, 8, 10 };

    [ObservableProperty]
    private bool _isEditMode;

    public bool IsCreateMode => !IsEditMode;
    public string DialogTitle => IsEditMode ? "Chỉnh sửa thông tin thuốc" : "Thêm thuốc mới vào danh mục";
    public string ConfirmButtonText => IsEditMode ? "✓ LƯU THAY ĐỔI" : "✓ THÊM THUỐC MỚI";

    [ObservableProperty]
    private string _code = string.Empty;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _activeIngredient = string.Empty;

    [ObservableProperty]
    private string _selectedCategory = "OTC";

    [ObservableProperty]
    private int _selectedVatRate = 5;

    [ObservableProperty]
    private string _baseUnitName = "Viên";

    [ObservableProperty]
    private string _minStockBaseInput = "50";

    // Chỉ dùng khi tạo thuốc mới (tự sinh đơn vị cơ sở trong MedicineUnits)
    [ObservableProperty]
    private string _baseSalePriceInput = string.Empty;

    [ObservableProperty]
    private string _baseBarcode = string.Empty;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);
    public string ResultMessage { get; private set; } = string.Empty;

    public event Action<bool>? CloseRequested;

    public MedicineEditorViewModel()
    {
    }

    public MedicineEditorViewModel(MedicineRepository medicineRepository)
    {
        _medicineRepository = medicineRepository;
    }

    public void LoadForEdit(Medicine medicine)
    {
        _editingMedicineId = medicine.Id;
        IsEditMode = true;
        Code = medicine.Code;
        Name = medicine.Name;
        ActiveIngredient = medicine.ActiveIngredient;
        SelectedCategory = medicine.Category;
        SelectedVatRate = medicine.VatRate;
        BaseUnitName = medicine.BaseUnitName;
        MinStockBaseInput = medicine.MinStockBase.ToString();
    }

    partial void OnIsEditModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsCreateMode));
        OnPropertyChanged(nameof(DialogTitle));
        OnPropertyChanged(nameof(ConfirmButtonText));
    }

    partial void OnValidationMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy || _medicineRepository is null) return;

        var code = Code.Trim().ToUpperInvariant();
        var name = Name.Trim();
        var ingredient = ActiveIngredient.Trim();
        var baseUnit = BaseUnitName.Trim();

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(ingredient) || string.IsNullOrWhiteSpace(baseUnit))
        {
            ValidationMessage = "Vui lòng điền đủ Mã thuốc, Tên biệt dược, Hoạt chất chính và Đơn vị cơ sở.";
            return;
        }

        if (!int.TryParse(MinStockBaseInput.Trim(), out int minStock) || minStock < 0)
        {
            ValidationMessage = "Ngưỡng tồn kho tối thiểu phải là số nguyên >= 0.";
            return;
        }

        long baseSalePrice = 0;
        if (!IsEditMode)
        {
            var cleanedPrice = BaseSalePriceInput.Replace(".", "").Replace(",", "").Trim();
            if (!long.TryParse(cleanedPrice, out baseSalePrice) || baseSalePrice < 0)
            {
                ValidationMessage = "Đơn giá bán cơ sở (đã gồm VAT) phải là số nguyên >= 0.";
                return;
            }
        }

        IsBusy = true;
        ValidationMessage = string.Empty;
        try
        {
            if (IsEditMode)
            {
                await _medicineRepository.UpdateMedicineAsync(new Medicine
                {
                    Id = _editingMedicineId,
                    Code = code,
                    Name = name,
                    ActiveIngredient = ingredient,
                    Category = SelectedCategory,
                    VatRate = SelectedVatRate,
                    BaseUnitName = baseUnit,
                    MinStockBase = minStock,
                    IsActive = true
                });

                ResultMessage = $"Đã cập nhật thông tin thuốc [{code}] {name}.";
            }
            else
            {
                var med = new Medicine
                {
                    Code = code,
                    Name = name,
                    ActiveIngredient = ingredient,
                    Category = SelectedCategory,
                    VatRate = SelectedVatRate,
                    BaseUnitName = baseUnit,
                    MinStockBase = minStock,
                    IsActive = true
                };

                var unit = new MedicineUnit
                {
                    UnitName = baseUnit,
                    ConversionRate = 1,
                    Barcode = string.IsNullOrWhiteSpace(BaseBarcode) ? null : BaseBarcode.Trim(),
                    SalePrice = baseSalePrice,
                    IsBaseUnit = true
                };

                await _medicineRepository.InsertMedicineAsync(med, new[] { unit });
                ResultMessage = $"Đã thêm thuốc mới [{code}] {name} kèm ĐVCS '{baseUnit}'.";
            }

            CloseRequested?.Invoke(true);
        }
        catch (Exception ex)
        {
            ValidationMessage = ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                ? "Mã thuốc hoặc mã vạch đã tồn tại trong hệ thống."
                : $"Lỗi lưu thuốc: {ex.Message}";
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
