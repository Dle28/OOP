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
            var study = catalog.CreateCpuMemoryStudy();
            var viewModel = new MainWindowViewModel(catalog, study);
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
            _ = viewModel.Experiment.InitializeAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
