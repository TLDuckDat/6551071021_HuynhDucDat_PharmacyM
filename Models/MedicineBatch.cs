namespace PharmacyManagement.Models
{
    public class MedicineBatch
    {
        public int Id { get; set; }
        public int MedicineId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        /// <summary>Định dạng ISO yyyy-MM-dd</summary>
        public string ExpiryDate { get; set; } = string.Empty;
        /// <summary>Giá vốn 1 đơn vị cơ sở nhân hệ số 100 (1/100 VNĐ) tránh sai số dấu phẩy động</summary>
        public long ImportPricePerBase100 { get; set; }
        /// <summary>Số lượng tồn kho theo đơn vị cơ sở nhỏ nhất</summary>
        public int QuantityBase { get; set; }
        /// <summary>"Active", "Quarantined" (Biệt trữ), hoặc "Expired"</summary>
        public string Status { get; set; } = "Active";
        public string SupplierName { get; set; } = string.Empty;
        public string ImportedAt { get; set; } = string.Empty;
        /// <summary> Optimistic Lock chống bán âm kho</summary>
        public int Version { get; set; } = 1;
    }
}
