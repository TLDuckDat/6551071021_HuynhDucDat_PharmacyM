namespace PharmacyManagement.Models
{
    public class Medicine
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        /// <summary>"OTC" (Không kê đơn) hoặc "ETC" (Kê đơn)</summary>
        public string Category { get; set; } = "OTC";
        /// <summary>Thuế suất GTGT: 0, 5, 8, 10 (%)</summary>
        public int VatRate { get; set; } = 5;
        /// <summary>Đơn vị cơ sở nhỏ nhất: Viên, Gói, Ống, Chai...</summary>
        public string BaseUnitName { get; set; } = "Viên";
        public int MinStockBase { get; set; } = 50;
        public bool IsActive { get; set; } = true;
    }
}
