using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;
using Xunit;

namespace PharmacyManagement.Tests;

public class TransactionalIntegrationTests
{
    [Fact]
    public async Task ShiftService_EnforcesSingleOpenShift_AndDiscrepancyExplanationRule()
    {
        await using var fx = new TestDbFixture();
        await fx.InitializeAsync();
        var admin = (await fx.UserRepo.GetByUsernameAsync("admin"))!;

        var (opened, shiftId, _) = await fx.ShiftService.OpenShiftAsync(admin.Id, 1_000_000);
        Assert.True(opened);
        Assert.True(shiftId > 0);

        // BR-11: Chặn mở ca thứ 2 khi đang có ca mở
        var (secondOpened, _, err2) = await fx.ShiftService.OpenShiftAsync(admin.Id, 500_000);
        Assert.False(secondOpened);
        Assert.NotEmpty(err2);

        // UC-04 bước e: Lệch > 20.000đ mà giải trình < 10 ký tự phải bị chặn
        var (closedShortNote, _, errNote) = await fx.ShiftService.CloseShiftAsync(shiftId, 950_000, "Thiếu");
        Assert.False(closedShortNote);
        Assert.Contains("20", errNote);

        // Nhập đủ giải trình >= 10 ký tự -> Chốt ca thành công
        var (closedOk, discrepancy, _) = await fx.ShiftService.CloseShiftAsync(shiftId, 950_000, "Thiếu tiền lẻ do thối nhầm hóa đơn buổi chiều");
        Assert.True(closedOk);
        Assert.Equal(-50_000, discrepancy);
        Assert.Null(await fx.ShiftService.GetOpenShiftAsync());
    }

    [Fact]
    public async Task CheckoutAndReturn_SplitsFefo_EnforcesOptimisticLock_AndRestoresOriginalBatch()
    {
        await using var fx = new TestDbFixture();
        await fx.InitializeAsync();
        var admin = (await fx.UserRepo.GetByUsernameAsync("admin"))!;

        // Tạo 1 tài khoản Cashier để test quyền duyệt 48h
        var cashierId = await fx.UserRepo.AddAsync(new User
        {
            Username = "cashier_test",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"),
            FullName = "Thu ngân Test",
            Role = "Cashier",
            IsActive = true
        });

        await fx.ShiftService.OpenShiftAsync(cashierId, 2_000_000);

        // Tạo thuốc Panadol Extra có 2 ĐVT (Viên=1, Vỉ=10) và 2 lô (L01 còn 15 viên, L02 còn 500 viên)
        var medId = await fx.MedicineRepo.InsertMedicineAsync(
            new Medicine
            {
                Code = "PANADOL",
                Name = "Panadol Extra",
                ActiveIngredient = "Paracetamol + Caffeine",
                Category = "OTC",
                VatRate = 5,
                BaseUnitName = "Viên",
                MinStockBase = 50
            },
            new[]
            {
                new MedicineUnit { UnitName = "Viên", ConversionRate = 1, SalePrice = 1500, IsBaseUnit = true },
                new MedicineUnit { UnitName = "Vỉ", ConversionRate = 10, SalePrice = 15000, Barcode = "893000000001", IsBaseUnit = false }
            });

        var units = (await fx.MedicineRepo.GetUnitsByMedicineIdAsync(medId)).ToList();
        var blisterUnit = units.Single(u => u.UnitName == "Vỉ");

        var batch1Id = await fx.MedicineRepo.InsertBatchAsync(new MedicineBatch
        {
            MedicineId = medId,
            BatchNumber = "L01",
            ExpiryDate = DateTime.Today.AddDays(40).ToString("yyyy-MM-dd"),
            ImportPricePerBase100 = 100_000, // 1.000đ/viên
            QuantityBase = 15,
            Status = "Active",
            SupplierName = "NCC A",
            ImportedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
        });

        var batch2Id = await fx.MedicineRepo.InsertBatchAsync(new MedicineBatch
        {
            MedicineId = medId,
            BatchNumber = "L02",
            ExpiryDate = DateTime.Today.AddMonths(18).ToString("yyyy-MM-dd"),
            ImportPricePerBase100 = 120_000, // 1.200đ/viên
            QuantityBase = 500,
            Status = "Active",
            SupplierName = "NCC A",
            ImportedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
        });

        // 1. Test BR-08 Optimistic Lock: truyền Version sai (99) -> phải ROLLBACK toàn phần
        var conflictResult = await fx.CheckoutService.ProcessCheckoutAsync(
            new CheckoutRequestDto
            {
                CashierId = cashierId,
                CashierName = "Thu ngân Test",
                PaymentMethod = "Cash",
                CashReceived = 50_000,
                Lines = new List<CheckoutCartLineDto>
                {
                    new()
                    {
                        MedicineId = medId, MedicineName = "Panadol Extra", Category = "OTC", VatRate = 5,
                        BaseUnitName = "Viên", UnitId = blisterUnit.Id, UnitName = "Vỉ",
                        ConversionRate = 10, Quantity = 2, UnitSalePrice = 15_000
                    }
                }
            },
            expectedBatchVersions: new Dictionary<int, int> { [batch1Id] = 99 });

        Assert.False(conflictResult.IsSuccess);
        Assert.True(conflictResult.IsConcurrencyConflict);
        Assert.Equal(15, (await fx.MedicineRepo.GetBatchByIdAsync(batch1Id))!.QuantityBase);

        // 2. Thanh toán hợp lệ: mua 2 Vỉ (20 Viên) -> tự động tách L01 (15 viên) + L02 (5 viên)
        var checkoutResult = await fx.CheckoutService.ProcessCheckoutAsync(
            new CheckoutRequestDto
            {
                CashierId = cashierId,
                CashierName = "Thu ngân Test",
                PaymentMethod = "Cash",
                CashReceived = 50_000,
                Lines = new List<CheckoutCartLineDto>
                {
                    new()
                    {
                        MedicineId = medId, MedicineName = "Panadol Extra", Category = "OTC", VatRate = 5,
                        BaseUnitName = "Viên", UnitId = blisterUnit.Id, UnitName = "Vỉ",
                        ConversionRate = 10, Quantity = 2, UnitSalePrice = 15_000
                    }
                }
            },
            expectedBatchVersions: new Dictionary<int, int> { [batch1Id] = 1, [batch2Id] = 1 });

        Assert.True(checkoutResult.IsSuccess, checkoutResult.ErrorMessage);
        Assert.NotNull(checkoutResult.CreatedInvoice);
        Assert.Equal(30_000, checkoutResult.CreatedInvoice!.TotalAmount);
        Assert.Equal(20_000, checkoutResult.ChangeAmount);
        Assert.Equal(2, checkoutResult.ReceiptLines.Count);

        // Kiểm tra tồn kho đã trừ chính xác từng lô
        Assert.Equal(0, (await fx.MedicineRepo.GetBatchByIdAsync(batch1Id))!.QuantityBase);
        Assert.Equal(495, (await fx.MedicineRepo.GetBatchByIdAsync(batch2Id))!.QuantityBase);

        // Kiểm tra doanh thu ca đã cộng 30.000đ tiền mặt
        var openShift = (await fx.ShiftService.GetOpenShiftAsync())!;
        Assert.Equal(30_000, openShift.SystemCash);

        // 3. Test Đổi trả một phần (BR-09): trả 5 viên từ dòng L01 (hoàn kho)
        var invoiceItems = (await fx.InvoiceRepo.GetItemsByInvoiceIdAsync(checkoutResult.CreatedInvoice.Id)).ToList();
        var l01Item = invoiceItems.Single(i => i.BatchId == batch1Id);

        var returnRes = await fx.SalesReturnService.ProcessReturnAsync(new SalesReturnRequestDto
        {
            OriginalInvoiceId = checkoutResult.CreatedInvoice.Id,
            RequestedByUserId = cashierId,
            IsRequesterAdmin = false,
            Reason = "Khách trả lại một phần",
            RefundMethod = "Cash",
            Lines = new List<SalesReturnLineInputDto>
            {
                new() { OriginalInvoiceItemId = l01Item.Id, BatchId = batch1Id, QtyBaseToReturn = 5, RestoreToStock = true }
            }
        });

        Assert.True(returnRes.IsSuccess, returnRes.ErrorMessage);
        // Hoàn tồn chính xác về đúng lô gốc L01 (từ 0 -> 5 viên), L02 giữ nguyên 495
        Assert.Equal(5, (await fx.MedicineRepo.GetBatchByIdAsync(batch1Id))!.QuantityBase);
        Assert.Equal(495, (await fx.MedicineRepo.GetBatchByIdAsync(batch2Id))!.QuantityBase);
        Assert.Equal(returnRes.TotalRefundAmount, (await fx.ShiftService.GetOpenShiftAsync())!.CashRefundTotal);

        // 4. Test chặn trả vượt quá số lượng còn lại lũy kế (đã mua 15, đã trả 5 -> còn 10, thử trả 11 phải lỗi)
        var overReturn = await fx.SalesReturnService.ProcessReturnAsync(new SalesReturnRequestDto
        {
            OriginalInvoiceId = checkoutResult.CreatedInvoice.Id,
            RequestedByUserId = cashierId,
            IsRequesterAdmin = false,
            Reason = "Thử trả vượt",
            RefundMethod = "Cash",
            Lines = new List<SalesReturnLineInputDto>
            {
                new() { OriginalInvoiceItemId = l01Item.Id, BatchId = batch1Id, QtyBaseToReturn = 11, RestoreToStock = true }
            }
        });
        Assert.False(overReturn.IsSuccess);

        // 5. Test hạn 48h cho Cashier: quá 48h không có mật khẩu Admin -> chặn; có mật khẩu Admin đúng -> duyệt
        var over48hTime = DateTime.Now.AddHours(50);
        var needAdminRes = await fx.SalesReturnService.ProcessReturnAsync(new SalesReturnRequestDto
        {
            OriginalInvoiceId = checkoutResult.CreatedInvoice.Id,
            RequestedByUserId = cashierId,
            IsRequesterAdmin = false,
            Reason = "Trả sau 50 giờ",
            RefundMethod = "Cash",
            Lines = new List<SalesReturnLineInputDto>
            {
                new() { OriginalInvoiceItemId = l01Item.Id, BatchId = batch1Id, QtyBaseToReturn = 2, RestoreToStock = false }
            }
        }, referenceNow: over48hTime);

        Assert.False(needAdminRes.IsSuccess);
        Assert.True(needAdminRes.RequiresAdminApproval);

        var approvedRes = await fx.SalesReturnService.ProcessReturnAsync(new SalesReturnRequestDto
        {
            OriginalInvoiceId = checkoutResult.CreatedInvoice.Id,
            RequestedByUserId = cashierId,
            IsRequesterAdmin = false,
            AdminApprovalPassword = "admin123",
            Reason = "Trả sau 50 giờ có Admin duyệt (hàng vỡ)",
            RefundMethod = "Cash",
            Lines = new List<SalesReturnLineInputDto>
            {
                new() { OriginalInvoiceItemId = l01Item.Id, BatchId = batch1Id, QtyBaseToReturn = 2, RestoreToStock = false }
            }
        }, referenceNow: over48hTime);

        Assert.True(approvedRes.IsSuccess, approvedRes.ErrorMessage);
        // Hàng vỡ (RestoreToStock = false) nên tồn L01 vẫn giữ nguyên 5
        Assert.Equal(5, (await fx.MedicineRepo.GetBatchByIdAsync(batch1Id))!.QuantityBase);
    }

    [Fact]
    public async Task ExcelImportService_ExportsCleanTemplate_ImportsValidWorkbook_AndRollsBackOnInvalidRow()
    {
        await using var fx = new TestDbFixture();
        await fx.InitializeAsync();

        var templatePath = Path.Combine(fx.TempDirectory, "template.xlsx");
        await fx.ExcelImportService.ExportTemplateAsync(templatePath);
        Assert.True(File.Exists(templatePath));

        // 1. Xác nhận file mẫu không chứa mock data (các sheet nhập liệu chỉ có dòng tiêu đề 1)
        using (var wb = new XLWorkbook(templatePath))
        {
            Assert.Equal(1, wb.Worksheet("Medicines").LastRowUsed()!.RowNumber());
            Assert.Equal(1, wb.Worksheet("MedicineUnits").LastRowUsed()!.RowNumber());
            Assert.Equal(1, wb.Worksheet("MedicineBatches").LastRowUsed()!.RowNumber());
            Assert.Equal(1, wb.Worksheet("DrugInteractions").LastRowUsed()!.RowNumber());

            // Điền dữ liệu hợp lệ vào cả 4 sheet
            var medWs = wb.Worksheet("Medicines");
            medWs.Cell(2, 1).Value = "MED-01";
            medWs.Cell(2, 2).Value = "Amoxicillin 500mg";
            medWs.Cell(2, 3).Value = "Amoxicillin";
            medWs.Cell(2, 4).Value = "ETC";
            medWs.Cell(2, 5).Value = 5;
            medWs.Cell(2, 6).Value = "Viên";
            medWs.Cell(2, 7).Value = 2000;
            medWs.Cell(2, 8).Value = "893100000001";
            medWs.Cell(2, 9).Value = 30;

            var unitWs = wb.Worksheet("MedicineUnits");
            unitWs.Cell(2, 1).Value = "MED-01";
            unitWs.Cell(2, 2).Value = "Hộp";
            unitWs.Cell(2, 3).Value = 100;
            unitWs.Cell(2, 4).Value = "893100000100";
            unitWs.Cell(2, 5).Value = 190000;

            var batchWs = wb.Worksheet("MedicineBatches");
            batchWs.Cell(2, 1).Value = "MED-01";
            batchWs.Cell(2, 2).Value = "LOT-XL-01";
            batchWs.Cell(2, 3).Value = DateTime.Today.AddMonths(12).ToString("yyyy-MM-dd");
            batchWs.Cell(2, 4).Value = "Hộp";
            batchWs.Cell(2, 5).Value = 3;
            batchWs.Cell(2, 6).Value = 120000;
            batchWs.Cell(2, 7).Value = "Dược Hậu Giang";

            var interWs = wb.Worksheet("DrugInteractions");
            interWs.Cell(2, 1).Value = "Warfarin";
            interWs.Cell(2, 2).Value = "Aspirin";
            interWs.Cell(2, 3).Value = "Major";
            interWs.Cell(2, 4).Value = "Nguy cơ xuất huyết nội";

            wb.Save();
        }

        // 2. Import thành công
        var importRes = await fx.ExcelImportService.ImportFromExcelAsync(templatePath);
        Assert.True(importRes.IsSuccess, string.Join("; ", importRes.Errors));
        Assert.Equal(1, importRes.MedicinesAdded);
        Assert.Equal(1, importRes.UnitsAdded);
        Assert.Equal(1, importRes.BatchesAdded);
        Assert.Equal(1, importRes.InteractionsAdded);

        var importedMed = (await fx.MedicineRepo.GetByCodeAsync("MED-01"))!;
        var batches = (await fx.MedicineRepo.GetBatchesByMedicineIdAsync(importedMed.Id)).ToList();
        Assert.Single(batches);
        Assert.Equal(300, batches[0].QuantityBase);          // 3 Hộp * 100 Viên
        Assert.Equal(120_000, batches[0].ImportPricePerBase100); // 120.000 / 100 * 100 = 120.000 (1.200đ/viên)

        // 3. Import lại cùng file -> tự động bỏ qua bản ghi đã tồn tại (Idempotent)
        var reimportRes = await fx.ExcelImportService.ImportFromExcelAsync(templatePath);
        Assert.True(reimportRes.IsSuccess);
        Assert.Equal(0, reimportRes.MedicinesAdded);
        Assert.Equal(4, reimportRes.SkippedCount);

        // 4. Test Rollback nguyên tử khi có dòng sai (HSD đã hết hạn)
        var invalidPath = Path.Combine(fx.TempDirectory, "invalid.xlsx");
        await fx.ExcelImportService.ExportTemplateAsync(invalidPath);
        using (var wb = new XLWorkbook(invalidPath))
        {
            var medWs = wb.Worksheet("Medicines");
            medWs.Cell(2, 1).Value = "MED-ROLLBACK";
            medWs.Cell(2, 2).Value = "Thuốc test rollback";
            medWs.Cell(2, 3).Value = "Test";
            medWs.Cell(2, 4).Value = "OTC";
            medWs.Cell(2, 5).Value = 5;
            medWs.Cell(2, 6).Value = "Viên";
            medWs.Cell(2, 7).Value = 1000;

            var batchWs = wb.Worksheet("MedicineBatches");
            batchWs.Cell(2, 1).Value = "MED-ROLLBACK";
            batchWs.Cell(2, 2).Value = "BAD-LOT";
            batchWs.Cell(2, 3).Value = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"); // Sai: hết hạn
            batchWs.Cell(2, 4).Value = "Viên";
            batchWs.Cell(2, 5).Value = 10;
            batchWs.Cell(2, 6).Value = 500;
            batchWs.Cell(2, 7).Value = "NCC";
            wb.Save();
        }

        var badRes = await fx.ExcelImportService.ImportFromExcelAsync(invalidPath);
        Assert.False(badRes.IsSuccess);
        Assert.NotEmpty(badRes.Errors);
        // Thuốc MED-ROLLBACK cũng phải được rollback hoàn toàn
        Assert.Null(await fx.MedicineRepo.GetByCodeAsync("MED-ROLLBACK"));
    }

    [Fact]
    public async Task BackupAndCsvExport_ProduceValidArtifacts()
    {
        await using var fx = new TestDbFixture();
        await fx.InitializeAsync();

        // Test sao lưu nóng WAL
        var backupFile = Path.Combine(fx.TempDirectory, "hot_backup.db");
        var (ok, msg) = await fx.BackupService.BackupDatabaseAsync(backupFile);
        Assert.True(ok, msg);
        Assert.True(File.Exists(backupFile));
        Assert.True(new FileInfo(backupFile).Length > 0);

        // Test xuất CSV có UTF-8 BOM (EF BB BF)
        var csvFile = Path.Combine(fx.TempDirectory, "report.csv");
        await fx.CsvExportService.ExportFinancialReportAsync(
            csvFile,
            DateTime.Today.AddDays(-7),
            DateTime.Today,
            new FinancialReportDto { GrossRevenue = 500_000, CostOfGoodsSold = 300_000, InvoiceCount = 2 },
            Array.Empty<InvoiceExportRowDto>());

        var rawBytes = await File.ReadAllBytesAsync(csvFile);
        Assert.True(rawBytes.Length > 3);
        Assert.Equal(0xEF, rawBytes[0]);
        Assert.Equal(0xBB, rawBytes[1]);
        Assert.Equal(0xBF, rawBytes[2]);
    }
}
