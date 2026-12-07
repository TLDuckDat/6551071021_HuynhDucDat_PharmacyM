namespace PharmacyManagement.Models
{
    public class InvoiceItem
    {
        public int Id { get; set; }
        public int InvoiceId { get; set; }
        public int BatchId { get; set; }
        public int UnitId { get; set; }
        public int QtySold { get; set; }
        public int QtyBaseUnit { get; set; }
        public int VatRate { get; set; }
        public long PreTaxAmount { get; set; }
        public long VatAmount { get; set; }
        public long FinalAmount { get; set; }
        /// <summary>Bản chụp giá vốn cơ sở x 100 tại thời điểm bán để tính lãi gộp chính xác</summary>
        public long UnitCostBase100 { get; set; }
    }
}
