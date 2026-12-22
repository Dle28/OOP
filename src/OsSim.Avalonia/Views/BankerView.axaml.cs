using Avalonia.Controls;
using Avalonia.Interactivity;

namespace OsSim.Avalonia.Views;

public partial class BankerView : UserControl
{
    public BankerView() => InitializeComponent();

    private void OnResetRagClicked(object? sender, RoutedEventArgs e)
    {
        LiveRagCanvas.ResetNodePositions();
    }
}
