namespace PharmacyManagement.Models
{
    public class SalesReturn
    {
        public int Id { get; set; }
        public int OriginalInvoiceId { get; set; }
        public int ShiftId { get; set; }
        public int ApprovedBy { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        /// <summary>"Cash" hoặc "Transfer"</summary>
        public string RefundMethod { get; set; } = "Cash";
        public long RefundAmount { get; set; }
    }
}
