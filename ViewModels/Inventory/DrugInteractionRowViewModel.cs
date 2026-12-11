using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace PharmacyManagement.ViewModels;

public partial class DrugInteractionRowViewModel
{
    private readonly Action<DrugInteractionRowViewModel>? _onDelete;

    public DrugInteractionRowViewModel(Action<DrugInteractionRowViewModel>? onDelete = null)
    {
        _onDelete = onDelete;
    }

    public int Id { get; set; }
    public string IngredientA { get; set; } = string.Empty;
    public string IngredientB { get; set; } = string.Empty;
    public string Severity { get; set; } = "Major";
    public string WarningMessage { get; set; } = string.Empty;
    public bool CanDelete { get; set; } = true;

    public string SeverityLabel => Severity == "Major" ? "Major (Nguy hiểm)" : "Moderate (Thận trọng)";
    public IBrush SeverityBg => Severity == "Major" ? SolidColorBrush.Parse("#FEE2E2") : SolidColorBrush.Parse("#FFEDD5");
    public IBrush SeverityFg => Severity == "Major" ? SolidColorBrush.Parse("#DC2626") : SolidColorBrush.Parse("#D97706");

    [RelayCommand]
    private void Delete() => _onDelete?.Invoke(this);
}
