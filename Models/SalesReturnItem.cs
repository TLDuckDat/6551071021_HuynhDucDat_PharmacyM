namespace PharmacyManagement.Models
{
    public class SalesReturnItem
    {
        public int Id { get; set; }
        public int ReturnId { get; set; }
        public int OriginalInvoiceItemId { get; set; }
        public int BatchId { get; set; }
        public bool RestoreToStock { get; set; } = true;
        public int QtyBaseReturned { get; set; }
        public long RefundLineAmount { get; set; }
    }
}
