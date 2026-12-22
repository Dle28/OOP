using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using OsSim.Application;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia;

public partial class App : global::Avalonia.Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var catalog = new SimulationCatalog();
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(catalog)
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
