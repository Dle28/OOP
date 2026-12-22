using Avalonia.Controls;
using Avalonia.Input;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnScrimPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.CloseSetupDrawerCommand.Execute(null);
        }
    }
}
