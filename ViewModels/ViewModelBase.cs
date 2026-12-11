using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PharmacyManagement.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    /// <summary>Nạp hoặc làm mới dữ liệu từ CSDL khi màn hình được hiển thị</summary>
    public virtual Task LoadAsync() => Task.CompletedTask;
}
