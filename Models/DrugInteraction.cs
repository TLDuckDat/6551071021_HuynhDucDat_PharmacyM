namespace PharmacyManagement.Models
{
    public class DrugInteraction
    {
        public int Id { get; set; }
        public string IngredientA { get; set; } = string.Empty;
        public string IngredientB { get; set; } = string.Empty;
        /// <summary>"Moderate" (Trung bình - Cam) hoặc "Major" (Nguy hiểm - Đỏ)</summary>
        public string Severity { get; set; } = "Moderate";
        public string WarningMessage { get; set; } = string.Empty;
    }
}
