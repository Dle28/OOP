using Avalonia.Controls;
using Avalonia.Interactivity;

namespace OsSim.Avalonia.Views;

public partial class SynchronizationView : UserControl
{
    public SynchronizationView() => InitializeComponent();

    private void OnResetRagClicked(object? sender, RoutedEventArgs e)
    {
        LiveSyncRag.ResetNodePositions();
    }
}
