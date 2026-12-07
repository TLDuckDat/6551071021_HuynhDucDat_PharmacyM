namespace PharmacyManagement.Models
{
    public class MedicineUnit
    {
        public int Id { get; set; }
        public int MedicineId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        /// <summary>Hệ số quy đổi ra BaseUnit (VD: 1 Hộp = 100 Viên => 100)</summary>
        public int ConversionRate { get; set; } = 1;
        public string? Barcode { get; set; }
        /// <summary>Đơn giá bán lẻ niêm yết đã gồm VAT (VNĐ)</summary>
        public long SalePrice { get; set; }
        public bool IsBaseUnit { get; set; }
    }
}
