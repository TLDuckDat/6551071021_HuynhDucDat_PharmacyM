namespace PharmacyManagement.Models
{
    public class CashShift
    {
        public int Id { get; set; }
        public int CashierId { get; set; }
        public string OpenedAt { get; set; } = string.Empty;
        public string? ClosedAt { get; set; }
        public long OpeningCash { get; set; }
        public long SystemCash { get; set; }
        public long SystemTransfer { get; set; }
        public long CashRefundTotal { get; set; }
        public long? ActualCash { get; set; }
        public long? Discrepancy { get; set; }
        public string? Note { get; set; }
        /// <summary>"Open" hoặc "Closed"</summary>
        public string Status { get; set; } = "Open";
    }
}
