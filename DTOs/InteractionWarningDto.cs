namespace PharmacyManagement.DTOs;

/// <summary>Thông tin cảnh báo tương tác thuốc hoặc trùng hoạt chất trong giỏ POS (BR-05)</summary>
public sealed record InteractionWarningDto(
    string Severity,
    bool IsDuplicateIngredient,
    string Title,
    string Message,
    string IngredientA,
    string IngredientB);
