using System.Collections.Generic;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PharmacyManagement.ViewModels;

public partial class InvoiceHistoryRowViewModel : ObservableObject
{
    public int Id { get; set; }
    public string InvoiceCode { get; set; } = string.Empty;
    public string CreatedAtIso { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string CashierName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string RawPaymentMethod { get; set; } = "Cash";
    public string PaymentMethod { get; set; } = "Tiền mặt";
    public long CashReceived { get; set; }
    public long TotalPreTax { get; set; }
    public long TotalVat { get; set; }
    public long TotalAmount { get; set; }
    public long TotalRefundedAmount { get; set; }
    public bool IsOver48Hours { get; set; }

    [ObservableProperty]
    private string _status = "Hoàn thành";

    public string TotalAmountFormatted => $"{TotalAmount:N0} ₫";

    public IBrush StatusBg => Status switch
    {
        "Hoàn thành" => SolidColorBrush.Parse("#DCFCE7"),
        "Đã hoàn toàn bộ" => SolidColorBrush.Parse("#FEE2E2"),
        _ => SolidColorBrush.Parse("#FEF3C7")
    };

    public IBrush StatusFg => Status switch
    {
        "Hoàn thành" => SolidColorBrush.Parse("#15803D"),
        "Đã hoàn toàn bộ" => SolidColorBrush.Parse("#B91C1C"),
        _ => SolidColorBrush.Parse("#B45309")
    };

    public List<InvoiceReturnLineViewModel> Lines { get; } = new();

    partial void OnStatusChanged(string value)
    {
        OnPropertyChanged(nameof(StatusBg));
        OnPropertyChanged(nameof(StatusFg));
    }
}
