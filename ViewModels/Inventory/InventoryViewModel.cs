using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;
using PharmacyManagement.Services;

namespace PharmacyManagement.ViewModels;

public partial class InventoryViewModel : ViewModelBase
{
    private readonly MedicineRepository? _medicineRepository;
    private readonly InteractionRepository? _interactionRepository;
    private readonly StockDisplayFormatter? _stockFormatter;
    private readonly ExcelImportService? _excelImportService;
    private readonly UserSession? _userSession;

    private readonly List<MedicineCatalogItemViewModel> _allMedicines = new();
    private readonly List<DrugInteractionRowViewModel> _allInteractionRules = new();

    public ObservableCollection<string> CategoryFilterOptions { get; } = new() { "Tất cả", "OTC", "ETC" };
    public ObservableCollection<string> SeverityOptions { get; } = new() { "Major", "Moderate" };

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    private string _selectedCategoryFilter = "Tất cả";

    public bool CanManageInventory => _userSession?.IsAdmin ?? true;

    public ObservableCollection<MedicineCatalogItemViewModel> FilteredMedicines { get; } = new();

    [ObservableProperty]
    private MedicineCatalogItemViewModel? _selectedMedicine;

    public ObservableCollection<MedicineUnitRowViewModel> CurrentUnits { get; } = new();
    public ObservableCollection<MedicineBatchRowViewModel> CurrentBatches { get; } = new();
    public ObservableCollection<DrugInteractionRowViewModel> InteractionRules { get; } = new();

    // Form thêm ĐVT nhanh (Tab 1)
    [ObservableProperty]
    private string _newUnitName = string.Empty;

    [ObservableProperty]
    private string _newConversionRate = "10";

    [ObservableProperty]
    private string _newBarcode = string.Empty;

    [ObservableProperty]
    private string _newSalePrice = string.Empty;

    // Form thêm Luật tương tác thuốc (Tab 3)
    [ObservableProperty]
    private string _newIngredientA = string.Empty;

    [ObservableProperty]
    private string _newIngredientB = string.Empty;

    [ObservableProperty]
    private string _selectedNewSeverity = "Major";

    [ObservableProperty]
    private string _newWarningMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Quản lý danh mục thuốc đa đơn vị tính, lô FEFO và nhập dữ liệu từ Excel (.xlsx).";

    public string SelectedMedicineHeader => SelectedMedicine is null
        ? "Chi tiết thuốc (Chưa chọn thuốc)"
        : $"Đang xem: [{SelectedMedicine.Code}] {SelectedMedicine.Name} — Hoạt chất: {SelectedMedicine.ActiveIngredient}";

    // Sự kiện tương tác với View (mở modal / file picker)
    public event Action<Medicine?>? RequestOpenMedicineEditor;
    public event Action<int?>? RequestOpenBatchImport;
    public event Action? RequestPickExcelImportFile;
    public event Action? RequestSaveExcelTemplateFile;

    public InventoryViewModel()
    {
    }

    public InventoryViewModel(
        MedicineRepository medicineRepository,
        InteractionRepository interactionRepository,
        StockDisplayFormatter stockFormatter,
        ExcelImportService excelImportService,
        UserSession userSession)
    {
        _medicineRepository = medicineRepository;
        _interactionRepository = interactionRepository;
        _stockFormatter = stockFormatter;
        _excelImportService = excelImportService;
        _userSession = userSession;
    }

    public override async Task LoadAsync()
    {
        OnPropertyChanged(nameof(CanManageInventory));

        if (_medicineRepository is null || _interactionRepository is null || _stockFormatter is null)
            return;

        try
        {
            var previousId = SelectedMedicine?.Id;
            var todayIso = DateTime.Today.ToString("yyyy-MM-dd");
            bool isAdmin = CanManageInventory;

            // Tải đồng thời danh mục thuốc, tất cả đơn vị tính, tất cả lô và luật tương tác (tránh N+1)
            var medicines = (await _medicineRepository.SearchAsync()).ToList();
            var allUnits = (await _medicineRepository.GetAllUnitsAsync())
                .GroupBy(u => u.MedicineId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var allBatches = (await _medicineRepository.GetAllBatchesAsync())
                .GroupBy(b => b.MedicineId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var interactions = (await _interactionRepository.GetAllAsync()).ToList();

            _allMedicines.Clear();
            foreach (var med in medicines)
            {
                allUnits.TryGetValue(med.Id, out var medUnits);
                allBatches.TryGetValue(med.Id, out var medBatches);
                medUnits ??= new List<MedicineUnit>();
                medBatches ??= new List<MedicineBatch>();

                int availableBase = medBatches
                    .Where(b => string.Equals(b.Status, "Active", StringComparison.OrdinalIgnoreCase)
                                && string.CompareOrdinal(b.ExpiryDate, todayIso) > 0
                                && b.QuantityBase > 0)
                    .Sum(b => b.QuantityBase);

                var itemVm = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
                {
                    Id = med.Id,
                    Code = med.Code,
                    Name = med.Name,
                    ActiveIngredient = med.ActiveIngredient,
                    Category = med.Category,
                    VatRate = med.VatRate,
                    BaseUnitName = med.BaseUnitName,
                    MinStockBase = med.MinStockBase,
                    FormattedStock = _stockFormatter.Format(availableBase, med.BaseUnitName, medUnits),
                    CanEdit = isAdmin
                };

                foreach (var u in medUnits.OrderBy(x => x.ConversionRate))
                {
                    itemVm.Units.Add(new MedicineUnitRowViewModel
                    {
                        Id = u.Id,
                        UnitName = u.UnitName,
                        ConversionRate = u.ConversionRate,
                        Barcode = u.Barcode ?? string.Empty,
                        SalePrice = u.SalePrice,
                        IsBaseUnit = u.IsBaseUnit
                    });
                }

                foreach (var b in medBatches.OrderBy(x => x.ExpiryDate).ThenBy(x => x.Id))
                {
                    itemVm.Batches.Add(new MedicineBatchRowViewModel(OnBatchStatusToggle)
                    {
                        Id = b.Id,
                        BatchNumber = b.BatchNumber,
                        ExpiryDate = b.ExpiryDate,
                        ImportPricePerBase100 = b.ImportPricePerBase100,
                        QuantityBase = b.QuantityBase,
                        BaseUnitName = med.BaseUnitName,
                        SupplierName = b.SupplierName,
                        Status = b.Status,
                        IsAdmin = isAdmin
                    });
                }

                _allMedicines.Add(itemVm);
            }

            _allInteractionRules.Clear();
            InteractionRules.Clear();
            foreach (var rule in interactions)
            {
                var row = new DrugInteractionRowViewModel(OnDeleteInteractionRule)
                {
                    Id = rule.Id,
                    IngredientA = rule.IngredientA,
                    IngredientB = rule.IngredientB,
                    Severity = rule.Severity,
                    WarningMessage = rule.WarningMessage,
                    CanDelete = isAdmin
                };
                _allInteractionRules.Add(row);
                InteractionRules.Add(row);
            }

            ApplyFilter(previousId);

            if (_allMedicines.Count == 0)
            {
                StatusMessage = isAdmin
                    ? "Kho thuốc đang trống. Hãy bấm '+ Thêm thuốc mới' hoặc 'Nhập Excel (.xlsx)' để đưa dữ liệu vào hệ thống."
                    : "Danh mục thuốc hiện chưa có dữ liệu.";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Lỗi tải danh mục kho: {ex.Message}";
        }
    }

    partial void OnSearchKeywordChanged(string value) => ApplyFilter(SelectedMedicine?.Id);
    partial void OnSelectedCategoryFilterChanged(string value) => ApplyFilter(SelectedMedicine?.Id);

    partial void OnSelectedMedicineChanged(MedicineCatalogItemViewModel? value)
    {
        OnPropertyChanged(nameof(SelectedMedicineHeader));
        CurrentUnits.Clear();
        CurrentBatches.Clear();
        if (value is null) return;

        foreach (var u in value.Units) CurrentUnits.Add(u);
        foreach (var b in value.Batches) CurrentBatches.Add(b);
    }

    private void ApplyFilter(int? preferredId = null)
    {
        var kw = SearchKeyword.Trim();
        var filtered = _allMedicines.Where(m =>
        {
            bool catOk = SelectedCategoryFilter == "Tất cả" ||
                         string.Equals(m.Category, SelectedCategoryFilter, StringComparison.OrdinalIgnoreCase);
            bool kwOk = string.IsNullOrEmpty(kw) ||
                        m.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        m.ActiveIngredient.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        m.Code.Contains(kw, StringComparison.OrdinalIgnoreCase);
            return catOk && kwOk;
        }).ToList();

        FilteredMedicines.Clear();
        foreach (var item in filtered) FilteredMedicines.Add(item);

        SelectedMedicine = FilteredMedicines.FirstOrDefault(x => x.Id == preferredId)
                           ?? FilteredMedicines.FirstOrDefault();
    }

    [RelayCommand]
    private void AddNewMedicine()
    {
        if (!CanManageInventory) return;
        RequestOpenMedicineEditor?.Invoke(null);
    }

    [RelayCommand]
    private void AddNewBatch()
    {
        if (!CanManageInventory) return;
        if (_allMedicines.Count == 0)
        {
            StatusMessage = "Chưa có thuốc nào trong danh mục. Vui lòng thêm thuốc mới hoặc nhập Excel trước khi nhập lô.";
            return;
        }
        RequestOpenBatchImport?.Invoke(SelectedMedicine?.Id);
    }

    [RelayCommand]
    private void ImportExcel()
    {
        if (!CanManageInventory) return;
        RequestPickExcelImportFile?.Invoke();
    }

    [RelayCommand]
    private void ExportExcelTemplate()
    {
        if (!CanManageInventory) return;
        RequestSaveExcelTemplateFile?.Invoke();
    }

    public async Task ExecuteExportExcelTemplateAsync(string destinationPath)
    {
        if (_excelImportService is null) return;
        try
        {
            await _excelImportService.ExportTemplateAsync(destinationPath);
            StatusMessage = $"✓ Đã xuất file mẫu Excel chuẩn 4 sheet tới: {System.IO.Path.GetFileName(destinationPath)}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"⚠ Lỗi tạo file mẫu Excel: {ex.Message}";
        }
    }

    public async Task ExecuteImportExcelAsync(string filePath)
    {
        if (_excelImportService is null) return;

        StatusMessage = "Đang đọc và kiểm tra dữ liệu từ tệp Excel...";
        var result = await _excelImportService.ImportFromExcelAsync(filePath);
        if (result.IsSuccess)
        {
            StatusMessage = $"✓ {result.BuildSummaryMessage()}";
            await LoadAsync();
        }
        else
        {
            var previewErrors = string.Join(" | ", result.Errors.Take(3));
            if (result.Errors.Count > 3)
            {
                previewErrors += $" ... (+{result.Errors.Count - 3} lỗi khác)";
            }
            StatusMessage = $"⚠ Nhập Excel thất bại ({result.Errors.Count} lỗi): {previewErrors}";
        }
    }

    [RelayCommand]
    private async Task AddUnitToSelectedMedicineAsync()
    {
        if (!CanManageInventory || _medicineRepository is null) return;
        if (SelectedMedicine is null)
        {
            StatusMessage = "Vui lòng chọn một mặt hàng thuốc phía trên trước khi thêm ĐVT.";
            return;
        }

        if (string.IsNullOrWhiteSpace(NewUnitName))
        {
            StatusMessage = "Vui lòng nhập tên Đơn vị tính (VD: Vỉ, Hộp, Lốc).";
            return;
        }

        if (!int.TryParse(NewConversionRate.Trim(), out var rate) || rate < 1)
        {
            StatusMessage = "Hệ số quy đổi phải là số nguyên >= 1.";
            return;
        }

        var cleanedPrice = NewSalePrice.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleanedPrice, out var price) || price < 0)
        {
            StatusMessage = "Giá bán lẻ phải là số nguyên >= 0.";
            return;
        }

        try
        {
            await _medicineRepository.AddUnitAsync(new MedicineUnit
            {
                MedicineId = SelectedMedicine.Id,
                UnitName = NewUnitName.Trim(),
                ConversionRate = rate,
                Barcode = string.IsNullOrWhiteSpace(NewBarcode) ? null : NewBarcode.Trim(),
                SalePrice = price,
                IsBaseUnit = false
            });

            var addedName = NewUnitName.Trim();
            var medName = SelectedMedicine.Name;
            NewUnitName = string.Empty;
            NewBarcode = string.Empty;
            NewSalePrice = string.Empty;

            await LoadAsync();
            StatusMessage = $"✓ Đã thêm ĐVT '{addedName}' (quy đổi = {rate}) cho {medName}.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                ? "⚠ Tên đơn vị tính hoặc mã vạch này đã tồn tại."
                : $"⚠ Lỗi thêm đơn vị tính: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AddInteractionRuleAsync()
    {
        if (!CanManageInventory || _interactionRepository is null) return;
        if (string.IsNullOrWhiteSpace(NewIngredientA) || string.IsNullOrWhiteSpace(NewIngredientB) || string.IsNullOrWhiteSpace(NewWarningMessage))
        {
            StatusMessage = "Vui lòng điền đủ Hoạt chất A, Hoạt chất B và Nội dung cảnh báo lâm sàng.";
            return;
        }

        try
        {
            var ingA = NewIngredientA.Trim();
            var ingB = NewIngredientB.Trim();

            if (await _interactionRepository.PairExistsAsync(ingA, ingB))
            {
                StatusMessage = $"⚠ Cặp tương tác '{ingA} + {ingB}' đã tồn tại trong hệ thống.";
                return;
            }

            await _interactionRepository.AddAsync(new DrugInteraction
            {
                IngredientA = ingA,
                IngredientB = ingB,
                Severity = SelectedNewSeverity,
                WarningMessage = NewWarningMessage.Trim()
            });

            NewIngredientA = string.Empty;
            NewIngredientB = string.Empty;
            NewWarningMessage = string.Empty;

            await LoadAsync();
            StatusMessage = $"✓ Đã lưu luật tương tác: {ingA} + {ingB} ({SelectedNewSeverity}).";
        }
        catch (Exception ex)
        {
            StatusMessage = $"⚠ Lỗi lưu luật tương tác: {ex.Message}";
        }
    }

    private void OnEditMedicine(MedicineCatalogItemViewModel med)
    {
        if (!CanManageInventory) return;
        RequestOpenMedicineEditor?.Invoke(new Medicine
        {
            Id = med.Id,
            Code = med.Code,
            Name = med.Name,
            ActiveIngredient = med.ActiveIngredient,
            Category = med.Category,
            VatRate = med.VatRate,
            BaseUnitName = med.BaseUnitName,
            MinStockBase = med.MinStockBase,
            IsActive = true
        });
    }

    private async void OnDeleteMedicine(MedicineCatalogItemViewModel med)
    {
        if (!CanManageInventory || _medicineRepository is null) return;
        try
        {
            await _medicineRepository.SoftDeleteMedicineAsync(med.Id);
            await LoadAsync();
            StatusMessage = $"✓ Đã ngừng kinh doanh thuốc [{med.Code}] {med.Name} (dữ liệu hóa đơn lịch sử vẫn được bảo toàn).";
        }
        catch (Exception ex)
        {
            StatusMessage = $"⚠ Lỗi ẩn thuốc: {ex.Message}";
        }
    }

    private async void OnBatchStatusToggle(MedicineBatchRowViewModel batch, string nextStatus)
    {
        if (!CanManageInventory || _medicineRepository is null) return;
        try
        {
            await _medicineRepository.UpdateBatchStatusAsync(batch.Id, nextStatus);
            await LoadAsync();
            StatusMessage = nextStatus == "Quarantined"
                ? $"✓ Lô {batch.BatchNumber} đã chuyển sang BIỆT TRỮ (Quarantined) — khóa xuất bán trên POS."
                : $"✓ Lô {batch.BatchNumber} đã được MỞ KHÓA BÁN (Active) trở lại.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"⚠ Lỗi cập nhật trạng thái lô {batch.BatchNumber}: {ex.Message}";
        }
    }

    private async void OnDeleteInteractionRule(DrugInteractionRowViewModel rule)
    {
        if (!CanManageInventory || _interactionRepository is null) return;
        try
        {
            await _interactionRepository.DeleteAsync(rule.Id);
            await LoadAsync();
            StatusMessage = $"✓ Đã xóa luật tương tác {rule.IngredientA} + {rule.IngredientB}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"⚠ Lỗi xóa luật tương tác: {ex.Message}";
        }
    }
}
