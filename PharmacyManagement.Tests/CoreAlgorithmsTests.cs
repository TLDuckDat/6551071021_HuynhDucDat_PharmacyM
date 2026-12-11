using System;
using System.Collections.Generic;
using System.Text;
using PharmacyManagement.Models;
using PharmacyManagement.Services;
using Xunit;

namespace PharmacyManagement.Tests;

public class CoreAlgorithmsTests
{
    [Fact]
    public void StockDisplayFormatter_DecomposesBoxBlisterTabletCorrectly()
    {
        var formatter = new StockDisplayFormatter();
        var units = new List<MedicineUnit>
        {
            new() { UnitName = "Viên", ConversionRate = 1, IsBaseUnit = true },
            new() { UnitName = "Vỉ", ConversionRate = 10 },
            new() { UnitName = "Hộp", ConversionRate = 100 }
        };

        Assert.Equal("3 Hộp, 4 Vỉ, 2 Viên", formatter.Format(342, "Viên", units));
        Assert.Equal("5 Vỉ", formatter.Format(50, "Viên", units));
        Assert.Equal("0 Viên", formatter.Format(0, "Viên", units));
    }

    [Theory]
    [InlineData(1, 1550, 5, 1600)]   // 1550 làm tròn về 1600 trước khi bóc VAT 5%
    [InlineData(3, 1234, 8, 3700)]   // 3702 làm tròn về 3700 trước khi bóc VAT 8%
    [InlineData(2, 50000, 10, 100000)]
    [InlineData(1, 25000, 0, 25000)]
    public void TaxRoundingService_RoundsTo100BeforeReverseVat_AndPreservesExactSum(
        int qty, long unitPrice, int vatRate, long expectedFinal)
    {
        var svc = new TaxRoundingService();
        var result = svc.CalculateLine(qty, unitPrice, vatRate);

        Assert.Equal(expectedFinal, result.FinalAmount);
        Assert.Equal(result.FinalAmount, result.PreTaxAmount + result.VatAmount);
        if (vatRate == 0)
        {
            Assert.Equal(0, result.VatAmount);
        }
    }

    [Fact]
    public void TaxRoundingService_AllocateAcrossFefoSlices_HasZeroRoundingDrift()
    {
        var svc = new TaxRoundingService();
        var slices = svc.AllocateLineTaxAcrossSlices(30000, 5, new[] { 15, 5 });

        Assert.Equal(2, slices.Count);
        Assert.Equal(30000, slices[0].FinalAmount + slices[1].FinalAmount);
        Assert.All(slices, s => Assert.Equal(s.FinalAmount, s.PreTaxAmount + s.VatAmount));
    }

    [Fact]
    public void TaxRoundingService_CalculatesImportPricePerBase100_PerBr07()
    {
        var svc = new TaxRoundingService();
        // 1 Hộp 100 Viên giá nhập 123,456 VNĐ -> 1,234.56 VNĐ/Viên -> 123,456 (x100)
        Assert.Equal(123456, svc.CalculateImportPricePerBase100(123456, 100));
        // 1 Vỉ 10 Viên giá nhập 15,000 VNĐ -> 1,500.00 VNĐ/Viên -> 150,000 (x100)
        Assert.Equal(150000, svc.CalculateImportPricePerBase100(15000, 10));
    }

    [Fact]
    public void FefoService_SplitsAcrossBatchesAndSkipsExpiredAndQuarantined()
    {
        var fefo = new FefoService(null!);
        var today = new DateTime(2026, 12, 11);

        var batches = new List<MedicineBatch>
        {
            new() { Id = 1, BatchNumber = "EXP-OLD", ExpiryDate = "2026-12-10", QuantityBase = 100, Status = "Active" },
            new() { Id = 2, BatchNumber = "EXP-TODAY", ExpiryDate = "2026-12-11", QuantityBase = 100, Status = "Active" },
            new() { Id = 3, BatchNumber = "QUAR", ExpiryDate = "2027-01-10", QuantityBase = 100, Status = "Quarantined" },
            new() { Id = 4, BatchNumber = "L01", ExpiryDate = "2027-01-20", QuantityBase = 15, Status = "Active", ImportPricePerBase100 = 100000, Version = 1 },
            new() { Id = 5, BatchNumber = "L02", ExpiryDate = "2028-06-01", QuantityBase = 500, Status = "Active", ImportPricePerBase100 = 110000, Version = 2 }
        };

        var result = fefo.AllocateFromBatches(batches, 20, today);

        Assert.True(result.IsSuccess);
        Assert.Equal(515, result.TotalAvailableBase);
        Assert.Equal(2, result.Slices.Count);
        Assert.Equal("L01", result.Slices[0].BatchNumber);
        Assert.Equal(15, result.Slices[0].QtyBaseAllocated);
        Assert.Equal("L02", result.Slices[1].BatchNumber);
        Assert.Equal(5, result.Slices[1].QtyBaseAllocated);
    }

    [Fact]
    public void InteractionChecker_DetectsDuplicateIngredientAndBidirectionalRules()
    {
        var checker = new InteractionCheckerService(null!);
        var rules = new List<DrugInteraction>
        {
            new() { Id = 1, IngredientA = "Ciprofloxacin", IngredientB = "Canxi", Severity = "Moderate", WarningMessage = "Giảm hấp thu kháng sinh" }
        };

        var cart = new List<InteractionCheckerService.CartMedicineInfo>
        {
            new(1, "Paracetamol 500mg", "Paracetamol"),
            new(2, "Panadol Extra", "Paracetamol + Caffeine"),
            new(3, "Ciprofloxacin 500mg", "Ciprofloxacin"),
            new(4, "Canxi D3 Extra", "Canxi + Vitamin D3")
        };

        var warnings = checker.Evaluate(cart, rules);

        Assert.Equal(2, warnings.Count);
        // Cảnh báo Major (trùng hoạt chất Paracetamol) luôn được xếp ưu tiên trước Moderate
        Assert.Equal("Major", warnings[0].Severity);
        Assert.True(warnings[0].IsDuplicateIngredient);
        Assert.Equal("Moderate", warnings[1].Severity);
        Assert.False(warnings[1].IsDuplicateIngredient);
    }

    [Fact]
    public void VietQrService_GeneratesValidEmvCoPayloadForVietcombankAccount()
    {
        var qrService = new VietQrService();
        var payload = qrService.BuildEmvCoPayload(150000, "HD-20261211-0001");

        Assert.StartsWith("000201010212", payload);
        Assert.Contains("A000000727", payload);
        Assert.Contains("970436", payload);       // Vietcombank BIN
        Assert.Contains("1023686467", payload);   // Số tài khoản người dùng cung cấp
        Assert.Contains("QRIBFTTA", payload);
        Assert.Contains("5303704", payload);      // VND
        Assert.Contains("5406150000", payload);   // Số tiền 150,000
        Assert.Contains("5802VN", payload);
        Assert.Contains("HD-20261211-0001", payload);

        // Xác minh checksum CRC16-CCITT-FALSE ở 4 ký tự cuối
        var body = payload[..^4];
        var actualCrc = payload[^4..];
        var expectedCrc = VietQrService.ComputeCrc16CcittFalse(Encoding.ASCII.GetBytes(body)).ToString("X4");
        Assert.Equal(expectedCrc, actualCrc);
    }
}
