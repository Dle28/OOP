using System.Windows;
using OsSim.Application;
using OsSim.Domain.CpuMemory;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var factory = new DefaultSimulationModuleFactory();
        var catalog = new SimulationCatalog(factory);
        var study = new CpuMemoryStudy(new CpuMemoryModule(
            factory.CreateCpuModule(),
            factory.CreateVirtualMemoryModule()));
        var model = new MainWindowViewModel(catalog, study);
        var window = new MainWindow(model);
        MainWindow = window;
        window.Show();
        await model.Experiment.InitializeAsync();
    }
}