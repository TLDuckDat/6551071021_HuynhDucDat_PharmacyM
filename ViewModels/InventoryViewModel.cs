using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public class MedicineUnitRowViewModel
{
    public int Id { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public int ConversionRate { get; set; } = 1;
    public string Barcode { get; set; } = string.Empty;
    public long SalePrice { get; set; }
    public bool IsBaseUnit { get; set; }

    public string ConversionDisplay => IsBaseUnit ? "1 (Đơn vị cơ sở)" : $"1 {UnitName} = {ConversionRate} ĐVCS";
    public string SalePriceFormatted => $"{SalePrice:N0} ₫";
    public string RoleBadge => IsBaseUnit ? "Cơ sở" : "Quy đổi";
}

public partial class MedicineBatchRowViewModel : ObservableObject
{
    private readonly Action<MedicineBatchRowViewModel>? _onStatusChanged;

    public MedicineBatchRowViewModel(Action<MedicineBatchRowViewModel>? onStatusChanged = null)
    {
        _onStatusChanged = onStatusChanged;
    }

    public int Id { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public long CostPerBaseUnit { get; set; }
    public int QuantityBase { get; set; }
    public string BaseUnitName { get; set; } = "Viên";
    public string SupplierName { get; set; } = string.Empty;

    [ObservableProperty]
    private string _status = "Active";

    public string CostFormatted => $"{CostPerBaseUnit:N0} ₫ / {BaseUnitName}";
    public string QuantityBaseDisplay => $"{QuantityBase:N0} {BaseUnitName}";

    public bool CanQuarantine => Status == "Active";
    public string QuarantineActionText => Status == "Active" ? "Chuyển Biệt trữ" : "Đã khóa";

    public IBrush StatusBackground => Status switch
    {
        "Active" => SolidColorBrush.Parse("#DCFCE7"),
        "Quarantined" => SolidColorBrush.Parse("#FFEDD5"),
        _ => SolidColorBrush.Parse("#FEE2E2")
    };

    public IBrush StatusForeground => Status switch
    {
        "Active" => SolidColorBrush.Parse("#15803D"),
        "Quarantined" => SolidColorBrush.Parse("#C2410C"),
        _ => SolidColorBrush.Parse("#B91C1C")
    };

    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(CanQuarantine));
        OnPropertyChanged(nameof(QuarantineActionText));
        OnPropertyChanged(nameof(StatusBackground));
        OnPropertyChanged(nameof(StatusForeground));
    }

    [RelayCommand]
    private void MoveToQuarantine()
    {
        if (Status != "Active") return;
        Status = "Quarantined";
        _onStatusChanged?.Invoke(this);
    }
}

public class DrugInteractionRowViewModel
{
    public int Id { get; set; }
    public string IngredientA { get; set; } = string.Empty;
    public string IngredientB { get; set; } = string.Empty;
    public string Severity { get; set; } = "Major";
    public string WarningMessage { get; set; } = string.Empty;

    public string SeverityLabel => Severity == "Major" ? "Major (Nguy hiểm)" : "Moderate (Thận trọng)";
    public IBrush SeverityBg => Severity == "Major" ? SolidColorBrush.Parse("#FEE2E2") : SolidColorBrush.Parse("#FFEDD5");
    public IBrush SeverityFg => Severity == "Major" ? SolidColorBrush.Parse("#DC2626") : SolidColorBrush.Parse("#D97706");
}

public partial class MedicineCatalogItemViewModel : ObservableObject
{
    private readonly Action<MedicineCatalogItemViewModel>? _onEdit;
    private readonly Action<MedicineCatalogItemViewModel>? _onDelete;

    public MedicineCatalogItemViewModel(
        Action<MedicineCatalogItemViewModel>? onEdit = null,
        Action<MedicineCatalogItemViewModel>? onDelete = null)
    {
        _onEdit = onEdit;
        _onDelete = onDelete;
    }

    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ActiveIngredient { get; set; } = string.Empty;
    public string Category { get; set; } = "OTC";
    public int VatRate { get; set; } = 5;
    public string BaseUnitName { get; set; } = "Viên";
    public string FormattedStock { get; set; } = string.Empty;

    public bool IsOtc => Category == "OTC";
    public bool IsEtc => Category == "ETC";
    public string VatDisplay => $"{VatRate}%";

    public List<MedicineUnitRowViewModel> Units { get; } = new();
    public List<MedicineBatchRowViewModel> Batches { get; } = new();

    [RelayCommand]
    private void Edit() => _onEdit?.Invoke(this);

    [RelayCommand]
    private void Delete() => _onDelete?.Invoke(this);
}

public partial class InventoryViewModel : ViewModelBase
{
    private readonly List<MedicineCatalogItemViewModel> _allMedicines = new();

    public ObservableCollection<string> CategoryFilterOptions { get; } = new() { "Tất cả", "OTC", "ETC" };
    public ObservableCollection<string> SeverityOptions { get; } = new() { "Major", "Moderate" };

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    private string _selectedCategoryFilter = "Tất cả";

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
    private string _statusMessage = "Đang hiển thị danh mục thuốc đa đơn vị tính & quản lý lô FEFO.";

    public string SelectedMedicineHeader => SelectedMedicine is null
        ? "Chi tiết thuốc (Chưa chọn thuốc)"
        : $"Đang xem: [{SelectedMedicine.Code}] {SelectedMedicine.Name} — Hoạt chất: {SelectedMedicine.ActiveIngredient}";

    public InventoryViewModel()
    {
        SeedMockInventory();
        ApplyFilter();
        SelectedMedicine = FilteredMedicines.FirstOrDefault();
    }

    partial void OnSearchKeywordChanged(string value) => ApplyFilter();
    partial void OnSelectedCategoryFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedMedicineChanged(MedicineCatalogItemViewModel? value)
    {
        OnPropertyChanged(nameof(SelectedMedicineHeader));
        CurrentUnits.Clear();
        CurrentBatches.Clear();
        if (value is null) return;

        foreach (var u in value.Units) CurrentUnits.Add(u);
        foreach (var b in value.Batches) CurrentBatches.Add(b);
    }

    private void ApplyFilter()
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

        var previousId = SelectedMedicine?.Id;
        FilteredMedicines.Clear();
        foreach (var item in filtered) FilteredMedicines.Add(item);

        SelectedMedicine = FilteredMedicines.FirstOrDefault(x => x.Id == previousId)
                           ?? FilteredMedicines.FirstOrDefault();
    }

    [RelayCommand]
    private void AddNewMedicine()
    {
        int nextNum = _allMedicines.Count + 1;
        var newMed = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = nextNum + 100,
            Code = $"MED-00{nextNum}",
            Name = $"Cetirizin Stada 10mg (Mẫu #{nextNum})",
            ActiveIngredient = "Cetirizine dihydrochloride",
            Category = "OTC",
            VatRate = 5,
            BaseUnitName = "Viên",
            FormattedStock = "1 Hộp, 0 Vỉ, 0 Viên"
        };
        newMed.Units.Add(new MedicineUnitRowViewModel { Id = 1, UnitName = "Viên", ConversionRate = 1, Barcode = $"893600010{nextNum}1", SalePrice = 800, IsBaseUnit = true });
        newMed.Units.Add(new MedicineUnitRowViewModel { Id = 2, UnitName = "Vỉ", ConversionRate = 10, Barcode = $"893600010{nextNum}2", SalePrice = 7_500, IsBaseUnit = false });
        newMed.Units.Add(new MedicineUnitRowViewModel { Id = 3, UnitName = "Hộp", ConversionRate = 100, Barcode = $"893600010{nextNum}3", SalePrice = 72_000, IsBaseUnit = false });
        newMed.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined)
        {
            Id = 500 + nextNum,
            BatchNumber = $"LOT-CET26{nextNum:D2}",
            ExpiryDate = "2028-06-30",
            CostPerBaseUnit = 520,
            QuantityBase = 100,
            BaseUnitName = "Viên",
            SupplierName = "Công ty TNHH Liên doanh Hasan - Dermapharm",
            Status = "Active"
        });

        _allMedicines.Insert(0, newMed);
        ApplyFilter();
        SelectedMedicine = newMed;
        StatusMessage = $"Đã thêm nhanh thuốc mẫu [{newMed.Code}] {newMed.Name}.";
    }

    [RelayCommand]
    private void AddNewBatch()
    {
        if (SelectedMedicine is null)
        {
            StatusMessage = "Vui lòng chọn một thuốc trên bảng trước khi nhập lô mới.";
            return;
        }

        var batch = new MedicineBatchRowViewModel(OnBatchQuarantined)
        {
            Id = SelectedMedicine.Batches.Count + 900,
            BatchNumber = $"LOT-NEW{DateTime.Now:HHmm}",
            ExpiryDate = "2028-09-15",
            CostPerBaseUnit = 1_450,
            QuantityBase = 200,
            BaseUnitName = SelectedMedicine.BaseUnitName,
            SupplierName = "CPC1 Hà Nội — Chi nhánh TP.HCM",
            Status = "Active"
        };

        SelectedMedicine.Batches.Insert(0, batch);
        CurrentBatches.Insert(0, batch);
        StatusMessage = $"Đã nhập lô mới {batch.BatchNumber} (+200 {SelectedMedicine.BaseUnitName}) cho {SelectedMedicine.Name}.";
    }

    [RelayCommand]
    private void AddUnitToSelectedMedicine()
    {
        if (SelectedMedicine is null) return;
        if (string.IsNullOrWhiteSpace(NewUnitName))
        {
            StatusMessage = "Vui lòng nhập tên Đơn vị tính (VD: Lốc, Thùng).";
            return;
        }

        if (!int.TryParse(NewConversionRate, out var rate) || rate <= 0)
        {
            StatusMessage = "Hệ số quy đổi phải là số nguyên dương.";
            return;
        }

        var cleanedPrice = NewSalePrice.Replace(".", "").Replace(",", "").Trim();
        if (!long.TryParse(cleanedPrice, out var price) || price <= 0)
        {
            StatusMessage = "Giá bán lẻ phải lớn hơn 0.";
            return;
        }

        var unit = new MedicineUnitRowViewModel
        {
            Id = SelectedMedicine.Units.Count + 1,
            UnitName = NewUnitName.Trim(),
            ConversionRate = rate,
            Barcode = string.IsNullOrWhiteSpace(NewBarcode) ? $"893850{DateTime.Now:mmss}" : NewBarcode.Trim(),
            SalePrice = price,
            IsBaseUnit = false
        };

        SelectedMedicine.Units.Add(unit);
        CurrentUnits.Add(unit);

        NewUnitName = string.Empty;
        NewBarcode = string.Empty;
        NewSalePrice = string.Empty;
        StatusMessage = $"Đã thêm ĐVT '{unit.UnitName}' (quy đổi = {unit.ConversionRate}) cho {SelectedMedicine.Name}.";
    }

    [RelayCommand]
    private void AddInteractionRule()
    {
        if (string.IsNullOrWhiteSpace(NewIngredientA) || string.IsNullOrWhiteSpace(NewIngredientB) || string.IsNullOrWhiteSpace(NewWarningMessage))
        {
            StatusMessage = "Vui lòng điền đủ Hoạt chất A, Hoạt chất B và Nội dung cảnh báo lâm sàng.";
            return;
        }

        var rule = new DrugInteractionRowViewModel
        {
            Id = InteractionRules.Count + 1,
            IngredientA = NewIngredientA.Trim(),
            IngredientB = NewIngredientB.Trim(),
            Severity = SelectedNewSeverity,
            WarningMessage = NewWarningMessage.Trim()
        };

        InteractionRules.Insert(0, rule);
        NewIngredientA = string.Empty;
        NewIngredientB = string.Empty;
        NewWarningMessage = string.Empty;
        StatusMessage = $"Đã lưu luật tương tác: {rule.IngredientA} + {rule.IngredientB} ({rule.Severity}).";
    }

    private void OnEditMedicine(MedicineCatalogItemViewModel med)
    {
        SelectedMedicine = med;
        StatusMessage = $"Đang chọn chỉnh sửa thông tin thuốc [{med.Code}] {med.Name}.";
    }

    private void OnDeleteMedicine(MedicineCatalogItemViewModel med)
    {
        _allMedicines.Remove(med);
        ApplyFilter();
        StatusMessage = $"Đã xóa thuốc [{med.Code}] {med.Name} khỏi danh sách hiển thị mẫu.";
    }

    private void OnBatchQuarantined(MedicineBatchRowViewModel batch)
    {
        StatusMessage = $"Lô {batch.BatchNumber} đã chuyển sang BIỆT TRỮ (Quarantined) — loại khỏi hàng đợi FEFO.";
    }

    private void SeedMockInventory()
    {
        var m1 = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = 1,
            Code = "MED-001",
            Name = "Panadol Extra Đỏ (GSK)",
            ActiveIngredient = "Paracetamol 500mg, Caffeine 65mg",
            Category = "OTC",
            VatRate = 5,
            BaseUnitName = "Viên",
            FormattedStock = "2 Hộp, 4 Vỉ, 5 Viên"
        };
        m1.Units.Add(new MedicineUnitRowViewModel { Id = 1, UnitName = "Viên", ConversionRate = 1, Barcode = "8934804021114", SalePrice = 2_000, IsBaseUnit = true });
        m1.Units.Add(new MedicineUnitRowViewModel { Id = 2, UnitName = "Vỉ", ConversionRate = 12, Barcode = "8934804021121", SalePrice = 22_000, IsBaseUnit = false });
        m1.Units.Add(new MedicineUnitRowViewModel { Id = 3, UnitName = "Hộp", ConversionRate = 180, Barcode = "8934804021138", SalePrice = 315_000, IsBaseUnit = false });
        m1.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 11, BatchNumber = "P2411A", ExpiryDate = "2027-04-15", CostPerBaseUnit = 1_420, QuantityBase = 137, SupplierName = "Zuellig Pharma Việt Nam", Status = "Active" });
        m1.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 12, BatchNumber = "P2503B", ExpiryDate = "2028-01-20", CostPerBaseUnit = 1_450, QuantityBase = 280, SupplierName = "Zuellig Pharma Việt Nam", Status = "Active" });
        m1.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 13, BatchNumber = "P2308X", ExpiryDate = "2026-11-30", CostPerBaseUnit = 1_380, QuantityBase = 24, SupplierName = "DKSH Pharma", Status = "Expired" });

        var m2 = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = 2,
            Code = "MED-002",
            Name = "Augmentin 1g (Amoxicillin/Clavulanate)",
            ActiveIngredient = "Amoxicillin 875mg, Clavulanic acid 125mg",
            Category = "ETC",
            VatRate = 5,
            BaseUnitName = "Viên",
            FormattedStock = "5 Hộp, 1 Vỉ, 3 Viên"
        };
        m2.Units.Add(new MedicineUnitRowViewModel { Id = 4, UnitName = "Viên", ConversionRate = 1, Barcode = "5010709310112", SalePrice = 18_000, IsBaseUnit = true });
        m2.Units.Add(new MedicineUnitRowViewModel { Id = 5, UnitName = "Vỉ", ConversionRate = 7, Barcode = "5010709310129", SalePrice = 124_000, IsBaseUnit = false });
        m2.Units.Add(new MedicineUnitRowViewModel { Id = 6, UnitName = "Hộp", ConversionRate = 14, Barcode = "5010709310136", SalePrice = 245_000, IsBaseUnit = false });
        m2.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 21, BatchNumber = "B2501A", ExpiryDate = "2027-01-28", CostPerBaseUnit = 14_200, QuantityBase = 28, SupplierName = "Phytopharma", Status = "Active" });
        m2.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 22, BatchNumber = "B2506C", ExpiryDate = "2027-10-15", CostPerBaseUnit = 14_500, QuantityBase = 52, SupplierName = "Phytopharma", Status = "Active" });

        var m3 = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = 3,
            Code = "MED-003",
            Name = "Aspirin 81mg Stella (Bao tan ở ruột)",
            ActiveIngredient = "Aspirin",
            Category = "ETC",
            VatRate = 5,
            BaseUnitName = "Viên",
            FormattedStock = "3 Hộp, 2 Vỉ, 0 Viên"
        };
        m3.Units.Add(new MedicineUnitRowViewModel { Id = 7, UnitName = "Viên", ConversionRate = 1, Barcode = "8936014930011", SalePrice = 600, IsBaseUnit = true });
        m3.Units.Add(new MedicineUnitRowViewModel { Id = 8, UnitName = "Vỉ", ConversionRate = 10, Barcode = "8936014930028", SalePrice = 5_500, IsBaseUnit = false });
        m3.Units.Add(new MedicineUnitRowViewModel { Id = 9, UnitName = "Hộp", ConversionRate = 100, Barcode = "8936014930035", SalePrice = 52_000, IsBaseUnit = false });
        m3.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 31, BatchNumber = "ASP2502", ExpiryDate = "2028-02-10", CostPerBaseUnit = 380, QuantityBase = 320, SupplierName = "Stellapharm J.V.", Status = "Active" });

        var m4 = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = 4,
            Code = "MED-004",
            Name = "Berocca Performance Hương Cam",
            ActiveIngredient = "Vitamin nhóm B, Vitamin C, Kẽm, Magnesi",
            Category = "OTC",
            VatRate = 8,
            BaseUnitName = "Viên",
            FormattedStock = "6 Tuýp, 0 Viên"
        };
        m4.Units.Add(new MedicineUnitRowViewModel { Id = 10, UnitName = "Viên", ConversionRate = 1, Barcode = "8886450112019", SalePrice = 10_000, IsBaseUnit = true });
        m4.Units.Add(new MedicineUnitRowViewModel { Id = 11, UnitName = "Tuýp", ConversionRate = 10, Barcode = "8886450112026", SalePrice = 96_000, IsBaseUnit = false });
        m4.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 41, BatchNumber = "BER2505", ExpiryDate = "2027-05-20", CostPerBaseUnit = 7_600, QuantityBase = 60, SupplierName = "Bayer Việt Nam", Status = "Active" });
        m4.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 42, BatchNumber = "BER2409Q", ExpiryDate = "2026-12-29", CostPerBaseUnit = 7_400, QuantityBase = 20, SupplierName = "Bayer Việt Nam", Status = "Quarantined" });

        var m5 = new MedicineCatalogItemViewModel(OnEditMedicine, OnDeleteMedicine)
        {
            Id = 5,
            Code = "MED-005",
            Name = "Warfarin 5mg (Chống đông máu)",
            ActiveIngredient = "Warfarin sodium",
            Category = "ETC",
            VatRate = 5,
            BaseUnitName = "Viên",
            FormattedStock = "1 Hộp, 8 Vỉ, 4 Viên"
        };
        m5.Units.Add(new MedicineUnitRowViewModel { Id = 12, UnitName = "Viên", ConversionRate = 1, Barcode = "8935009911014", SalePrice = 3_500, IsBaseUnit = true });
        m5.Units.Add(new MedicineUnitRowViewModel { Id = 13, UnitName = "Vỉ", ConversionRate = 10, Barcode = "8935009911021", SalePrice = 34_000, IsBaseUnit = false });
        m5.Units.Add(new MedicineUnitRowViewModel { Id = 14, UnitName = "Hộp", ConversionRate = 100, Barcode = "8935009911038", SalePrice = 330_000, IsBaseUnit = false });
        m5.Batches.Add(new MedicineBatchRowViewModel(OnBatchQuarantined) { Id = 51, BatchNumber = "WF2504", ExpiryDate = "2028-04-01", CostPerBaseUnit = 2_450, QuantityBase = 184, SupplierName = "Dược Hậu Giang (DHG)", Status = "Active" });

        _allMedicines.AddRange(new[] { m1, m2, m3, m4, m5 });

        InteractionRules.Add(new DrugInteractionRowViewModel
        {
            Id = 1,
            IngredientA = "Warfarin",
            IngredientB = "Aspirin",
            Severity = "Major",
            WarningMessage = "Tăng mạnh nguy cơ xuất huyết tiêu hóa & nội sọ nặng. Chống chỉ định phối hợp nếu không có chỉ định chuyên khoa tim mạch."
        });
        InteractionRules.Add(new DrugInteractionRowViewModel
        {
            Id = 2,
            IngredientA = "Clarithromycin",
            IngredientB = "Simvastatin",
            Severity = "Major",
            WarningMessage = "Ức chế CYP3A4 làm tăng nồng độ Simvastatin huyết tương, nguy cơ tiêu cơ vân cấp."
        });
        InteractionRules.Add(new DrugInteractionRowViewModel
        {
            Id = 3,
            IngredientA = "Aspirin",
            IngredientB = "Ibuprofen",
            Severity = "Moderate",
            WarningMessage = "Ibuprofen cạnh tranh gắn kết COX-1 làm giảm tác dụng bảo vệ tim mạch của Aspirin liều thấp."
        });
        InteractionRules.Add(new DrugInteractionRowViewModel
        {
            Id = 4,
            IngredientA = "Ciprofloxacin",
            IngredientB = "Magnesi / Kẽm",
            Severity = "Moderate",
            WarningMessage = "Tạo phức chelat làm giảm hấp thu kháng sinh Quinolon. Hướng dẫn uống cách nhau ít nhất 2 giờ."
        });
    }
}
