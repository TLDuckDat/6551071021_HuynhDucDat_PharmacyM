using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using PharmacyManagement.Data;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Dịch vụ xuất tệp mẫu Excel (.xlsx) và nhập dữ liệu hàng loạt (Thuốc, Đa ĐVT, Lô hàng, Luật tương tác) vào SQLite trong 1 Transaction nguyên tử.
/// </summary>
public class ExcelImportService
{
    private static readonly int[] AllowedVatRates = { 0, 5, 8, 10 };

    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly MedicineRepository _medicineRepository;
    private readonly InteractionRepository _interactionRepository;
    private readonly TaxRoundingService _taxRoundingService;

    public ExcelImportService(
        SqliteConnectionFactory connectionFactory,
        MedicineRepository medicineRepository,
        InteractionRepository interactionRepository,
        TaxRoundingService taxRoundingService)
    {
        _connectionFactory = connectionFactory;
        _medicineRepository = medicineRepository;
        _interactionRepository = interactionRepository;
        _taxRoundingService = taxRoundingService;
    }

    /// <summary>
    /// Tạo tệp mẫu Excel (.xlsx) chuẩn cấu trúc 4 sheet nhập liệu + 1 sheet Hướng dẫn (không chứa mock data).
    /// </summary>
    public Task ExportTemplateAsync(string destinationFilePath)
    {
        return Task.Run(() =>
        {
            var dir = Path.GetDirectoryName(destinationFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using var wb = new XLWorkbook();

            // Sheet 1: Hướng dẫn sử dụng
            var guide = wb.Worksheets.Add("HuongDan");
            guide.Cell(1, 1).Value = "HƯỚNG DẪN NHẬP DỮ LIỆU TỪ EXCEL VÀO PHARMACYM";
            guide.Cell(1, 1).Style.Font.Bold = true;
            guide.Cell(1, 1).Style.Font.FontSize = 14;
            guide.Cell(2, 1).Value = "1. Có thể điền 1 sheet hoặc cả 4 sheet (Medicines, MedicineUnits, MedicineBatches, DrugInteractions). Giữ nguyên dòng tiêu đề ở hàng 1.";
            guide.Cell(3, 1).Value = "2. Sheet Medicines: Category chỉ nhận 'OTC' hoặc 'ETC'; VatRate nhận 0, 5, 8 hoặc 10; hệ thống tự tạo Đơn vị cơ sở từ BaseUnitName / BaseSalePrice / BaseBarcode.";
            guide.Cell(4, 1).Value = "3. Sheet MedicineUnits: Dùng để thêm các đơn vị quy đổi lớn hơn (VD: Vỉ = 10, Hộp = 100) cho MedicineCode đã có trong hệ thống hoặc vừa khai báo ở sheet Medicines.";
            guide.Cell(5, 1).Value = "4. Sheet MedicineBatches: ExpiryDate định dạng yyyy-MM-dd hoặc ô Date của Excel (bắt buộc > ngày hôm nay); ImportUnitName phải khớp 1 ĐVT của thuốc đó.";
            guide.Cell(6, 1).Value = "5. Sheet DrugInteractions: Severity chỉ nhận 'Moderate' hoặc 'Major'.";
            guide.Cell(7, 1).Value = "6. Toàn bộ quá trình nhập chạy trong 1 giao dịch nguyên tử (ACID): nếu có lỗi định dạng ở bất kỳ dòng nào, hệ thống sẽ báo rõ tên Sheet & số dòng để bạn chỉnh sửa.";
            guide.Columns().AdjustToContents();

            // Sheet 2: Medicines
            CreateHeaderSheet(wb, "Medicines", new[]
            {
                "Code", "Name", "ActiveIngredient", "Category", "VatRate",
                "BaseUnitName", "BaseSalePrice", "BaseBarcode", "MinStockBase"
            });

            // Sheet 3: MedicineUnits
            CreateHeaderSheet(wb, "MedicineUnits", new[]
            {
                "MedicineCode", "UnitName", "ConversionRate", "Barcode", "SalePrice"
            });

            // Sheet 4: MedicineBatches
            CreateHeaderSheet(wb, "MedicineBatches", new[]
            {
                "MedicineCode", "BatchNumber", "ExpiryDate", "ImportUnitName",
                "ImportQty", "ImportPricePerUnit", "SupplierName"
            });

            // Sheet 5: DrugInteractions
            CreateHeaderSheet(wb, "DrugInteractions", new[]
            {
                "IngredientA", "IngredientB", "Severity", "WarningMessage"
            });

            wb.SaveAs(destinationFilePath);
        });
    }

    /// <summary>
    /// Đọc tệp Excel (.xlsx), kiểm tra hợp lệ toàn bộ các sheet và ghi vào SQLite trong một giao dịch BEGIN IMMEDIATE.
    /// </summary>
    public async Task<ExcelImportResultDto> ImportFromExcelAsync(string filePath)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            errors.Add("Không tìm thấy tệp Excel đã chọn.");
            return new ExcelImportResultDto { IsSuccess = false, Errors = errors };
        }

        XLWorkbook workbook;
        try
        {
            // Mở chế độ chia sẻ đọc để vẫn import được ngay cả khi người dùng đang mở file trên Excel
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var ms = new MemoryStream();
            await fs.CopyToAsync(ms);
            ms.Position = 0;
            workbook = new XLWorkbook(ms);
        }
        catch (Exception ex)
        {
            errors.Add($"Không đọc được tệp Excel (.xlsx): {ex.Message}");
            return new ExcelImportResultDto { IsSuccess = false, Errors = errors };
        }

        using (workbook)
        {
            var medSheet = FindSheet(workbook, "Medicines");
            var unitSheet = FindSheet(workbook, "MedicineUnits");
            var batchSheet = FindSheet(workbook, "MedicineBatches");
            var interSheet = FindSheet(workbook, "DrugInteractions");

            if (medSheet is null && unitSheet is null && batchSheet is null && interSheet is null)
            {
                errors.Add("Tệp Excel không chứa sheet hợp lệ nào (cần ít nhất 1 trong các sheet: Medicines, MedicineUnits, MedicineBatches, DrugInteractions).");
                return new ExcelImportResultDto { IsSuccess = false, Errors = errors };
            }

            var result = new ExcelImportResultDto { IsSuccess = true, Errors = errors };

            await using var conn = await _connectionFactory.CreateSqliteConnectionAsync();
            await using var tx = conn.BeginTransaction(deferred: false); // BEGIN IMMEDIATE

            try
            {
                // 1. Nhập Sheet Medicines (kèm BaseUnit)
                if (medSheet is not null)
                {
                    await ImportMedicinesSheetAsync(medSheet, conn, tx, result, errors);
                }

                // 2. Nhập Sheet MedicineUnits
                if (unitSheet is not null)
                {
                    await ImportUnitsSheetAsync(unitSheet, conn, tx, result, errors);
                }

                // 3. Nhập Sheet MedicineBatches
                if (batchSheet is not null)
                {
                    await ImportBatchesSheetAsync(batchSheet, conn, tx, result, errors);
                }

                // 4. Nhập Sheet DrugInteractions
                if (interSheet is not null)
                {
                    await ImportInteractionsSheetAsync(interSheet, conn, tx, result, errors);
                }

                if (errors.Count > 0)
                {
                    await tx.RollbackAsync();
                    return new ExcelImportResultDto
                    {
                        IsSuccess = false,
                        Errors = errors
                    };
                }

                await tx.CommitAsync();
                return result;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                errors.Add($"Lỗi ghi dữ liệu vào SQLite: {ex.Message}");
                return new ExcelImportResultDto
                {
                    IsSuccess = false,
                    Errors = errors
                };
            }
        }
    }

    private async Task ImportMedicinesSheetAsync(
        IXLWorksheet sheet,
        Microsoft.Data.Sqlite.SqliteConnection conn,
        Microsoft.Data.Sqlite.SqliteTransaction tx,
        ExcelImportResultDto result,
        List<string> errors)
    {
        var headers = ReadHeaderMap(sheet);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

        for (int r = 2; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            if (IsRowEmpty(row, headers.Values)) continue;

            var code = GetString(row, headers, "Code");
            var name = GetString(row, headers, "Name");
            var ingredient = GetString(row, headers, "ActiveIngredient");
            var category = GetString(row, headers, "Category").ToUpperInvariant();
            var vatStr = GetString(row, headers, "VatRate");
            var baseUnitName = GetString(row, headers, "BaseUnitName");
            var basePriceStr = GetString(row, headers, "BaseSalePrice");
            var baseBarcode = GetString(row, headers, "BaseBarcode");
            var minStockStr = GetString(row, headers, "MinStockBase");

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(ingredient) || string.IsNullOrWhiteSpace(baseUnitName))
            {
                errors.Add($"[Medicines - Dòng {r}] Thiếu thông tin bắt buộc (Code, Name, ActiveIngredient, BaseUnitName).");
                continue;
            }

            if (category != "OTC" && category != "ETC")
            {
                errors.Add($"[Medicines - Dòng {r}] Category '{category}' không hợp lệ (chỉ nhận OTC hoặc ETC).");
                continue;
            }

            if (!int.TryParse(vatStr, out int vatRate) || !AllowedVatRates.Contains(vatRate))
            {
                errors.Add($"[Medicines - Dòng {r}] VatRate '{vatStr}' không hợp lệ (chỉ nhận 0, 5, 8 hoặc 10).");
                continue;
            }

            if (!TryParseMoney(basePriceStr, out long baseSalePrice) || baseSalePrice < 0)
            {
                errors.Add($"[Medicines - Dòng {r}] BaseSalePrice '{basePriceStr}' không hợp lệ.");
                continue;
            }

            int minStock = 50;
            if (!string.IsNullOrWhiteSpace(minStockStr) && (!int.TryParse(minStockStr, out minStock) || minStock < 0))
            {
                errors.Add($"[Medicines - Dòng {r}] MinStockBase '{minStockStr}' phải là số nguyên >= 0.");
                continue;
            }

            var existing = await _medicineRepository.GetByCodeAsync(code, conn, tx);
            if (existing is not null)
            {
                result.SkippedCount++;
                continue;
            }

            var med = new Medicine
            {
                Code = code,
                Name = name,
                ActiveIngredient = ingredient,
                Category = category,
                VatRate = vatRate,
                BaseUnitName = baseUnitName,
                MinStockBase = minStock,
                IsActive = true
            };

            var baseUnit = new MedicineUnit
            {
                UnitName = baseUnitName,
                ConversionRate = 1,
                Barcode = string.IsNullOrWhiteSpace(baseBarcode) ? null : baseBarcode,
                SalePrice = baseSalePrice,
                IsBaseUnit = true
            };

            try
            {
                await _medicineRepository.InsertMedicineInTransactionAsync(conn, tx, med, new[] { baseUnit });
                result.MedicinesAdded++;
            }
            catch (Exception ex)
            {
                errors.Add($"[Medicines - Dòng {r}] Không thể lưu thuốc '{code}': {ex.Message}");
            }
        }
    }

    private async Task ImportUnitsSheetAsync(
        IXLWorksheet sheet,
        Microsoft.Data.Sqlite.SqliteConnection conn,
        Microsoft.Data.Sqlite.SqliteTransaction tx,
        ExcelImportResultDto result,
        List<string> errors)
    {
        var headers = ReadHeaderMap(sheet);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

        for (int r = 2; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            if (IsRowEmpty(row, headers.Values)) continue;

            var medCode = GetString(row, headers, "MedicineCode");
            var unitName = GetString(row, headers, "UnitName");
            var rateStr = GetString(row, headers, "ConversionRate");
            var barcode = GetString(row, headers, "Barcode");
            var priceStr = GetString(row, headers, "SalePrice");

            if (string.IsNullOrWhiteSpace(medCode) || string.IsNullOrWhiteSpace(unitName))
            {
                errors.Add($"[MedicineUnits - Dòng {r}] Thiếu MedicineCode hoặc UnitName.");
                continue;
            }

            if (!int.TryParse(rateStr, out int rate) || rate < 1)
            {
                errors.Add($"[MedicineUnits - Dòng {r}] ConversionRate '{rateStr}' phải là số nguyên >= 1.");
                continue;
            }

            if (!TryParseMoney(priceStr, out long salePrice) || salePrice < 0)
            {
                errors.Add($"[MedicineUnits - Dòng {r}] SalePrice '{priceStr}' không hợp lệ.");
                continue;
            }

            var med = await _medicineRepository.GetByCodeAsync(medCode, conn, tx);
            if (med is null)
            {
                errors.Add($"[MedicineUnits - Dòng {r}] Không tìm thấy thuốc có mã '{medCode}'.");
                continue;
            }

            var existingUnits = (await _medicineRepository.GetUnitsByMedicineIdAsync(med.Id, conn, tx)).ToList();
            if (existingUnits.Any(u => string.Equals(u.UnitName, unitName, StringComparison.OrdinalIgnoreCase)))
            {
                result.SkippedCount++;
                continue;
            }

            try
            {
                await _medicineRepository.AddUnitAsync(new MedicineUnit
                {
                    MedicineId = med.Id,
                    UnitName = unitName,
                    ConversionRate = rate,
                    Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode,
                    SalePrice = salePrice,
                    IsBaseUnit = false
                }, conn, tx);

                result.UnitsAdded++;
            }
            catch (Exception ex)
            {
                errors.Add($"[MedicineUnits - Dòng {r}] Không thể thêm ĐVT '{unitName}' cho '{medCode}': {ex.Message}");
            }
        }
    }

    private async Task ImportBatchesSheetAsync(
        IXLWorksheet sheet,
        Microsoft.Data.Sqlite.SqliteConnection conn,
        Microsoft.Data.Sqlite.SqliteTransaction tx,
        ExcelImportResultDto result,
        List<string> errors)
    {
        var headers = ReadHeaderMap(sheet);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        var today = DateTime.Today;
        var importedAtIso = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");

        for (int r = 2; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            if (IsRowEmpty(row, headers.Values)) continue;

            var medCode = GetString(row, headers, "MedicineCode");
            var batchNumber = GetString(row, headers, "BatchNumber");
            var importUnitName = GetString(row, headers, "ImportUnitName");
            var qtyStr = GetString(row, headers, "ImportQty");
            var importPriceStr = GetString(row, headers, "ImportPricePerUnit");
            var supplier = GetString(row, headers, "SupplierName");

            if (string.IsNullOrWhiteSpace(medCode) || string.IsNullOrWhiteSpace(batchNumber) || string.IsNullOrWhiteSpace(supplier))
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Thiếu thông tin bắt buộc (MedicineCode, BatchNumber, SupplierName).");
                continue;
            }

            if (!TryGetExpiryDate(row, headers, "ExpiryDate", out var expiryDate))
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Hạn sử dụng (ExpiryDate) không hợp lệ (dùng định dạng yyyy-MM-dd).");
                continue;
            }

            if (expiryDate.Date <= today)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Hạn sử dụng của lô '{batchNumber}' ({expiryDate:yyyy-MM-dd}) phải lớn hơn ngày hiện tại.");
                continue;
            }

            if (!int.TryParse(qtyStr, out int importQty) || importQty <= 0)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] ImportQty '{qtyStr}' phải là số nguyên dương.");
                continue;
            }

            if (!TryParseMoney(importPriceStr, out long importPricePerUnit) || importPricePerUnit < 0)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] ImportPricePerUnit '{importPriceStr}' không hợp lệ.");
                continue;
            }

            var med = await _medicineRepository.GetByCodeAsync(medCode, conn, tx);
            if (med is null)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Không tìm thấy thuốc có mã '{medCode}'.");
                continue;
            }

            if (await _medicineRepository.BatchExistsAsync(med.Id, batchNumber, conn, tx))
            {
                result.SkippedCount++;
                continue;
            }

            var units = (await _medicineRepository.GetUnitsByMedicineIdAsync(med.Id, conn, tx)).ToList();
            var matchedUnit = string.IsNullOrWhiteSpace(importUnitName)
                ? units.FirstOrDefault(u => u.IsBaseUnit)
                : units.FirstOrDefault(u => string.Equals(u.UnitName, importUnitName, StringComparison.OrdinalIgnoreCase));

            if (matchedUnit is null)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Không tìm thấy đơn vị nhập '{importUnitName}' của thuốc '{medCode}'.");
                continue;
            }

            int qtyBase = importQty * matchedUnit.ConversionRate;
            long importPricePerBase100 = _taxRoundingService.CalculateImportPricePerBase100(importPricePerUnit, matchedUnit.ConversionRate);

            try
            {
                await _medicineRepository.InsertBatchAsync(new MedicineBatch
                {
                    MedicineId = med.Id,
                    BatchNumber = batchNumber,
                    ExpiryDate = expiryDate.ToString("yyyy-MM-dd"),
                    ImportPricePerBase100 = importPricePerBase100,
                    QuantityBase = qtyBase,
                    Status = "Active",
                    SupplierName = supplier,
                    ImportedAt = importedAtIso,
                    Version = 1
                }, conn, tx);

                result.BatchesAdded++;
            }
            catch (Exception ex)
            {
                errors.Add($"[MedicineBatches - Dòng {r}] Lỗi lưu lô '{batchNumber}': {ex.Message}");
            }
        }
    }

    private async Task ImportInteractionsSheetAsync(
        IXLWorksheet sheet,
        Microsoft.Data.Sqlite.SqliteConnection conn,
        Microsoft.Data.Sqlite.SqliteTransaction tx,
        ExcelImportResultDto result,
        List<string> errors)
    {
        var headers = ReadHeaderMap(sheet);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

        for (int r = 2; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            if (IsRowEmpty(row, headers.Values)) continue;

            var ingA = GetString(row, headers, "IngredientA");
            var ingB = GetString(row, headers, "IngredientB");
            var severityRaw = GetString(row, headers, "Severity");
            var message = GetString(row, headers, "WarningMessage");

            if (string.IsNullOrWhiteSpace(ingA) || string.IsNullOrWhiteSpace(ingB) || string.IsNullOrWhiteSpace(message))
            {
                errors.Add($"[DrugInteractions - Dòng {r}] Thiếu thông tin bắt buộc (IngredientA, IngredientB, WarningMessage).");
                continue;
            }

            string severity;
            if (string.Equals(severityRaw, "Major", StringComparison.OrdinalIgnoreCase))
                severity = "Major";
            else if (string.Equals(severityRaw, "Moderate", StringComparison.OrdinalIgnoreCase))
                severity = "Moderate";
            else
            {
                errors.Add($"[DrugInteractions - Dòng {r}] Severity '{severityRaw}' không hợp lệ (chỉ nhận Moderate hoặc Major).");
                continue;
            }

            if (await _interactionRepository.PairExistsAsync(ingA, ingB, conn, tx))
            {
                result.SkippedCount++;
                continue;
            }

            try
            {
                await _interactionRepository.AddAsync(new DrugInteraction
                {
                    IngredientA = ingA,
                    IngredientB = ingB,
                    Severity = severity,
                    WarningMessage = message
                }, conn, tx);

                result.InteractionsAdded++;
            }
            catch (Exception ex)
            {
                errors.Add($"[DrugInteractions - Dòng {r}] Lỗi lưu cặp tương tác '{ingA} + {ingB}': {ex.Message}");
            }
        }
    }

    private static void CreateHeaderSheet(XLWorkbook wb, string sheetName, string[] headers)
    {
        var ws = wb.Worksheets.Add(sheetName);
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static IXLWorksheet? FindSheet(XLWorkbook wb, string name)
    {
        return wb.Worksheets.FirstOrDefault(w => string.Equals(w.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }

    private static Dictionary<string, int> ReadHeaderMap(IXLWorksheet sheet)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var headerRow = sheet.Row(1);
        var lastCol = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (int c = 1; c <= lastCol; c++)
        {
            var title = headerRow.Cell(c).GetString().Trim();
            if (!string.IsNullOrEmpty(title) && !map.ContainsKey(title))
            {
                map[title] = c;
            }
        }
        return map;
    }

    private static bool IsRowEmpty(IXLRow row, IEnumerable<int> cols)
    {
        foreach (var col in cols)
        {
            if (!string.IsNullOrWhiteSpace(row.Cell(col).GetFormattedString()))
                return false;
        }
        return true;
    }

    private static string GetString(IXLRow row, Dictionary<string, int> headers, string columnName)
    {
        if (!headers.TryGetValue(columnName, out int col)) return string.Empty;
        var cell = row.Cell(col);
        if (cell.IsEmpty()) return string.Empty;
        return cell.Value.IsText ? cell.GetString().Trim() : cell.GetFormattedString().Trim();
    }

    private static bool TryParseMoney(string input, out long value)
    {
        var cleaned = input.Replace(".", "").Replace(",", "").Replace("₫", "").Replace("VNĐ", "", StringComparison.OrdinalIgnoreCase).Trim();
        return long.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryGetExpiryDate(IXLRow row, Dictionary<string, int> headers, string columnName, out DateTime date)
    {
        date = default;
        if (!headers.TryGetValue(columnName, out int col)) return false;
        var cell = row.Cell(col);
        if (cell.IsEmpty()) return false;

        if (cell.DataType == XLDataType.DateTime)
        {
            date = cell.GetDateTime();
            return true;
        }

        var text = cell.GetFormattedString().Trim();
        var formats = new[] { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "yyyy/MM/dd" };
        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
