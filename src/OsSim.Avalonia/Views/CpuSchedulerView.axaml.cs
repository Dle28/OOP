using Avalonia.Controls;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia.Views;

public partial class CpuSchedulerView : UserControl
{
    public CpuSchedulerView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => AttachStorageProvider();
        DataContextChanged += (_, _) => AttachStorageProvider();
    }

    private void AttachStorageProvider()
    {
        if (DataContext is CpuSchedulerViewModel viewModel)
            viewModel.StorageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
    }
}
