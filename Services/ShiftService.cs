using System;
using System.Threading.Tasks;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Quản lý vòng đời ca làm việc đơn nhất và kiểm soát lệch quỹ tiền mặt (FR-01.04, UC-04, BR-11).
/// </summary>
public class ShiftService
{
    public const long DiscrepancyExplanationThreshold = 20_000L;
    public const int MinimumExplanationLength = 10;

    private readonly CashShiftRepository _shiftRepository;

    public ShiftService(CashShiftRepository shiftRepository)
    {
        _shiftRepository = shiftRepository;
    }

    public Task<CashShift?> GetOpenShiftAsync() => _shiftRepository.GetOpenShiftAsync();

    public Task<(CashShift Shift, string CashierName)?> GetOpenShiftWithCashierAsync()
        => _shiftRepository.GetOpenShiftWithCashierNameAsync();

    public long CalculateExpectedDrawerCash(CashShift shift)
        => shift.OpeningCash + shift.SystemCash - shift.CashRefundTotal;

    public long CalculateDiscrepancy(CashShift shift, long actualCash)
        => actualCash - CalculateExpectedDrawerCash(shift);

    public bool RequiresExplanation(long discrepancy)
        => Math.Abs(discrepancy) > DiscrepancyExplanationThreshold;

    /// <summary>Mở ca mới — chặn mở đồng thời quá 1 ca đang hoạt động (BR-11)</summary>
    public async Task<(bool Success, int ShiftId, string ErrorMessage)> OpenShiftAsync(int cashierId, long openingCash)
    {
        if (openingCash < 0)
        {
            return (false, 0, "Tiền mặt đầu ca không được âm.");
        }

        var existing = await _shiftRepository.GetOpenShiftAsync();
        if (existing is not null)
        {
            return (false, existing.Id, $"Hệ thống đang có Ca #{existing.Id} mở từ {existing.OpenedAt}. Vui lòng chốt ca cũ trước.");
        }

        var shiftId = await _shiftRepository.OpenShiftAsync(cashierId, openingCash);
        return (true, shiftId, string.Empty);
    }

    /// <summary>Chốt ca và kiểm tra bắt buộc nhập giải trình >= 10 ký tự nếu |Lệch quỹ| > 20.000 VNĐ</summary>
    public async Task<(bool Success, long Discrepancy, string ErrorMessage)> CloseShiftAsync(
        int shiftId,
        long actualCash,
        string? note)
    {
        if (actualCash < 0)
        {
            return (false, 0, "Số tiền thực kiểm không hợp lệ.");
        }

        var openShift = await _shiftRepository.GetOpenShiftAsync();
        if (openShift is null || openShift.Id != shiftId)
        {
            return (false, 0, "Không tìm thấy ca làm việc đang mở để chốt.");
        }

        long discrepancy = CalculateDiscrepancy(openShift, actualCash);
        var trimmedNote = note?.Trim() ?? string.Empty;

        if (RequiresExplanation(discrepancy) && trimmedNote.Length < MinimumExplanationLength)
        {
            return (
                false,
                discrepancy,
                $"Chênh lệch quỹ vượt {DiscrepancyExplanationThreshold:N0} VNĐ! Bắt buộc nhập ghi chú giải trình tối thiểu {MinimumExplanationLength} ký tự.");
        }

        await _shiftRepository.CloseShiftAsync(
            shiftId,
            actualCash,
            discrepancy,
            string.IsNullOrWhiteSpace(trimmedNote) ? null : trimmedNote);

        return (true, discrepancy, string.Empty);
    }
}
