namespace PharmacyManagement.Models
{
    public class Invoice
    {
        public int Id { get; set; }
        public string InvoiceCode { get; set; } = string.Empty;
        public int ShiftId { get; set; }
        public int CashierId { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        /// <summary>"Cash" hoặc "Transfer"</summary>
        public string PaymentMethod { get; set; } = "Cash";
        public long CashReceived { get; set; }
        public string? DoctorName { get; set; }
        public string? PrescriptionImagePath { get; set; }
        public long TotalPreTax { get; set; }
        public long TotalVat { get; set; }
        public long TotalAmount { get; set; }
    }
}
