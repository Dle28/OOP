using System.Windows;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;
using OsSim.Domain.Synchronization;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ICpuSchedulingPolicy[] additionalCpuPolicies = [];
        IPageReplacementPolicy[] additionalMemoryPolicies = [];
        var cpu = new CpuSchedulingModule(additionalCpuPolicies);
        var memory = new VirtualMemoryModule(additionalMemoryPolicies);
        var catalog = new SimulationCatalog(cpu, new SynchronizationModule(), memory);
        var study = new CpuMemoryStudy(new CpuMemoryModule(cpu, memory));
        var model = new MainWindowViewModel(catalog, study);
        var window = new MainWindow(model);
        MainWindow = window;
        window.Show();
        await model.Experiment.InitializeAsync();
    }
}
