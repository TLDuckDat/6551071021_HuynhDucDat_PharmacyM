using System;
using System.Collections.Generic;
using PharmacyManagement.DTOs;

namespace PharmacyManagement.Services;

/// <summary>
/// Chuẩn hóa tính toán tiền tệ số nguyên, làm tròn về bội số 100 VNĐ trước khi bóc tách ngược VAT (BR-06)
/// và tính đơn giá vốn cơ sở nhân 100 (BR-07).
/// </summary>
public class TaxRoundingService
{
    /// <summary>
    /// Tính thành tiền dòng và bóc tách ngược thuế GTGT theo đúng thứ tự BR-06:
    /// (1) Raw = QtySold * SalePrice
    /// (2) FinalAmount = Round(Raw / 100) * 100
    /// (3) PreTaxAmount = Round(FinalAmount / (1 + VatRate / 100))
    /// (4) VatAmount = FinalAmount - PreTaxAmount (đảm bảo luôn khớp 100%, không lệch 1 đồng)
    /// </summary>
    public TaxLineResult CalculateLine(int qtySold, long unitSalePrice, int vatRate)
    {
        if (qtySold <= 0 || unitSalePrice <= 0)
        {
            return new TaxLineResult(0, 0, 0, 0);
        }

        long raw = (long)qtySold * unitSalePrice;
        long finalAmount = RoundToNearest100(raw);
        return SplitPreTaxAndVat(finalAmount, vatRate, raw);
    }

    /// <summary>Làm tròn thương mại về bội số 100 VNĐ</summary>
    public long RoundToNearest100(long rawAmount)
    {
        if (rawAmount <= 0) return 0;
        return (long)Math.Round(rawAmount / 100.0, MidpointRounding.AwayFromZero) * 100L;
    }

    /// <summary>Bóc tách ngược tiền trước thuế và tiền thuế GTGT từ số tiền đã gồm thuế</summary>
    public TaxLineResult SplitPreTaxAndVat(long finalAmount, int vatRate, long? rawAmount = null)
    {
        if (finalAmount <= 0)
        {
            return new TaxLineResult(rawAmount ?? 0, 0, 0, 0);
        }

        long preTaxAmount = vatRate <= 0
            ? finalAmount
            : (long)Math.Round(finalAmount / (1.0 + vatRate / 100.0), MidpointRounding.AwayFromZero);

        long vatAmount = finalAmount - preTaxAmount;
        return new TaxLineResult(rawAmount ?? finalAmount, finalAmount, preTaxAmount, vatAmount);
    }

    /// <summary>
    /// Phân bổ thành tiền của 1 dòng giỏ hàng khi tách xuất qua nhiều lô FEFO.
    /// Phần làm tròn dư được dồn vào lát lô cuối cùng để tổng các lát bằng chính xác FinalAmount của dòng gốc.
    /// </summary>
    public List<TaxLineResult> AllocateLineTaxAcrossSlices(
        long totalLineFinalAmount,
        int vatRate,
        IReadOnlyList<int> sliceBaseQuantities)
    {
        var results = new List<TaxLineResult>(sliceBaseQuantities.Count);
        if (sliceBaseQuantities.Count == 0) return results;

        int totalBase = 0;
        foreach (var q in sliceBaseQuantities) totalBase += q;

        long allocatedSoFar = 0;
        for (int i = 0; i < sliceBaseQuantities.Count; i++)
        {
            long sliceFinal;
            if (i == sliceBaseQuantities.Count - 1)
            {
                sliceFinal = Math.Max(0, totalLineFinalAmount - allocatedSoFar);
            }
            else
            {
                sliceFinal = totalBase > 0
                    ? (long)Math.Round((double)totalLineFinalAmount * sliceBaseQuantities[i] / totalBase, MidpointRounding.AwayFromZero)
                    : 0;
                allocatedSoFar += sliceFinal;
            }

            results.Add(SplitPreTaxAndVat(sliceFinal, vatRate));
        }

        return results;
    }

    /// <summary>
    /// Tính đơn giá vốn 1 đơn vị cơ sở nhân 100 (1/100 VNĐ) để tránh sai số dấu phẩy động (BR-07).
    /// </summary>
    public long CalculateImportPricePerBase100(long importPricePerUnit, int conversionRate)
    {
        if (importPricePerUnit <= 0 || conversionRate <= 0) return 0;
        return (long)Math.Round((double)importPricePerUnit * 100.0 / conversionRate, MidpointRounding.AwayFromZero);
    }

    /// <summary>Tính tiền hoàn trả theo tỷ lệ số lượng cơ sở trả trên dòng hóa đơn gốc</summary>
    public long CalculateProportionalRefund(long originalLineFinalAmount, int originalQtyBase, int qtyBaseReturned, int alreadyReturnedBase)
    {
        if (qtyBaseReturned <= 0 || originalQtyBase <= 0) return 0;

        // Nếu hoàn trả hết phần còn lại của dòng gốc, trả chính xác phần tiền còn lại chưa hoàn
        if (alreadyReturnedBase + qtyBaseReturned >= originalQtyBase)
        {
            long alreadyRefundedApprox = alreadyReturnedBase == 0
                ? 0
                : (long)Math.Round((double)originalLineFinalAmount * alreadyReturnedBase / originalQtyBase, MidpointRounding.AwayFromZero);
            return Math.Max(0, originalLineFinalAmount - alreadyRefundedApprox);
        }

        return (long)Math.Round((double)originalLineFinalAmount * qtyBaseReturned / originalQtyBase, MidpointRounding.AwayFromZero);
    }
}
