using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;

namespace OsSim.Wpf.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(SimulationCatalog catalog, CpuMemoryStudy study)
    {
        Cpu = new CpuSchedulerViewModel(catalog);
        Synchronization = new SynchronizationViewModel(catalog);
        Memory = new VirtualMemoryViewModel(catalog);
        ResourceAllocation = new BankerViewModel(catalog);
        Experiment = new CpuMemoryViewModel(study);
        NavigationItems =
        [
            new SimulationNavigationItem(SimulationArea.Cpu, "01", "Lập lịch CPU", "Gantt · MLFQ · I/O"),
            new SimulationNavigationItem(SimulationArea.Synchronization, "02", "Đồng bộ tiến trình", "Mutex · Semaphore · Deadlock"),
            new SimulationNavigationItem(SimulationArea.Memory, "03", "Bộ nhớ ảo", "TLB · R/M · Swap"),
            new SimulationNavigationItem(SimulationArea.ResourceAllocation, "04", "Khóa & Deadlock", "Banker · RAG"),
            new SimulationNavigationItem(SimulationArea.CpuMemory, "05", "CPU → Bộ nhớ", "So sánh chính sách")
        ];
        NavigationItems[0].SetSelected(true);
    }

    public CpuSchedulerViewModel Cpu { get; }

    public SynchronizationViewModel Synchronization { get; }

    public VirtualMemoryViewModel Memory { get; }

    public BankerViewModel ResourceAllocation { get; }

    public CpuMemoryViewModel Experiment { get; }

    public IReadOnlyList<SimulationNavigationItem> NavigationItems { get; }

    [ObservableProperty]
    private SimulationArea selectedArea = SimulationArea.Cpu;

    [ObservableProperty]
    private bool isSetupDrawerOpen;

    [ObservableProperty]
    private bool isQuizModeEnabled;

    [ObservableProperty]
    private bool isDarkTheme;

    public string ThemeToggleLabel => IsDarkTheme ? "Sáng" : "Tối";

    public ISimulationAreaViewModel ActiveViewModel => SelectedArea switch
    {
        SimulationArea.Synchronization => Synchronization,
        SimulationArea.Memory => Memory,
        SimulationArea.ResourceAllocation => ResourceAllocation,
        SimulationArea.CpuMemory => Experiment,
        _ => Cpu
    };

    [RelayCommand]
    private void NavigateTo(SimulationNavigationItem item)
    {
        SelectedArea = item.Area;
    }

    [RelayCommand]
    private void ToggleSetupDrawer()
    {
        IsSetupDrawerOpen = !IsSetupDrawerOpen;
    }

    [RelayCommand]
    private void CloseSetupDrawer()
    {
        IsSetupDrawerOpen = false;
    }

    [RelayCommand]
    private void ToggleQuizMode()
    {
        IsQuizModeEnabled = !IsQuizModeEnabled;
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
        Themes.AppTheme.Apply(IsDarkTheme);
        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    [RelayCommand]
    private void SelectQuizOption(string optionKey)
    {
        ActiveViewModel.AnswerQuiz(optionKey);
    }

    partial void OnSelectedAreaChanged(SimulationArea value)
    {
        foreach (var item in NavigationItems)
        {
            item.SetSelected(item.Area == value);
        }

        OnPropertyChanged(nameof(ActiveViewModel));
    }
}
