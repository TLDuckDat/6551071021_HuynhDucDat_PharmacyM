using System;
using Avalonia.Controls;
using PharmacyManagement.ViewModels;

namespace PharmacyManagement.Views.Dialogs;

public partial class MedicineEditorDialog : Window
{
    private MedicineEditorViewModel? _subscribedVm;

    public MedicineEditorDialog()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.CloseRequested -= HandleCloseRequested;
        }

        _subscribedVm = DataContext as MedicineEditorViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.CloseRequested += HandleCloseRequested;
        }
    }

    private void HandleCloseRequested(bool result)
    {
        Close(result);
    }
}
