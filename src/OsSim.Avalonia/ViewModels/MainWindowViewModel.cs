using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OsSim.Application;

namespace OsSim.Avalonia.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(ISimulationCatalog catalog, CpuMemoryStudy study)
    {
        Cpu = new CpuSchedulerViewModel(catalog);
        Synchronization = new SynchronizationViewModel(catalog);
        Memory = new VirtualMemoryViewModel(catalog);
        ResourceAllocation = new BankerViewModel(catalog);
        Experiment = new CpuMemoryViewModel(study);
        NavigationItems =
        [
            new(SimulationArea.Cpu, "Lập lịch CPU", "Gantt · MLFQ · I/O"),
            new(SimulationArea.Synchronization, "Đồng bộ tiến trình", "Mutex · Semaphore · Deadlock"),
            new(SimulationArea.Memory, "Bộ nhớ ảo", "TLB · R/M · Swap"),
            new(SimulationArea.ResourceAllocation, "Khóa & Deadlock", "Banker · RAG"),
            new(SimulationArea.CpuMemory, "CPU → Bộ nhớ", "So sánh chính sách")
        ];
        NavigationItems[0].IsSelected = true;
    }

    public CpuSchedulerViewModel Cpu { get; }
    public SynchronizationViewModel Synchronization { get; }
    public VirtualMemoryViewModel Memory { get; }
    public BankerViewModel ResourceAllocation { get; }
    public CpuMemoryViewModel Experiment { get; }
    public IReadOnlyList<SimulationNavigationItem> NavigationItems { get; }

    [ObservableProperty] private SimulationArea selectedArea = SimulationArea.Cpu;
    [ObservableProperty] private bool isSetupDrawerOpen;
    [ObservableProperty] private bool isQuizModeEnabled;
    [ObservableProperty] private bool isDarkMode;

    public string ThemeToggleLabel => IsDarkMode ? "Sáng" : "Tối";

    public ISimulationAreaViewModel ActiveViewModel => SelectedArea switch
    {
        SimulationArea.Synchronization => Synchronization,
        SimulationArea.Memory => Memory,
        SimulationArea.ResourceAllocation => ResourceAllocation,
        SimulationArea.CpuMemory => Experiment,
        _ => Cpu
    };

    public bool IsCpuSelected => SelectedArea == SimulationArea.Cpu;
    public bool IsSyncSelected => SelectedArea == SimulationArea.Synchronization;
    public bool IsMemorySelected => SelectedArea == SimulationArea.Memory;
    public bool IsBankerSelected => SelectedArea == SimulationArea.ResourceAllocation;
    public bool IsCpuMemorySelected => SelectedArea == SimulationArea.CpuMemory;

    [RelayCommand] private void NavigateTo(SimulationNavigationItem item) => SelectedArea = item.Area;
    [RelayCommand] private void ToggleSetupDrawer() => IsSetupDrawerOpen = !IsSetupDrawerOpen;
    [RelayCommand] private void CloseSetupDrawer() => IsSetupDrawerOpen = false;
    [RelayCommand] private void ToggleQuizMode() => IsQuizModeEnabled = !IsQuizModeEnabled;
    [RelayCommand] private void ToggleTheme() => IsDarkMode = !IsDarkMode;
    [RelayCommand] private void SelectQuizOption(string key) => ActiveViewModel.AnswerQuiz(key);

    partial void OnIsDarkModeChanged(bool value)
    {
        Themes.AppTheme.Apply(value);
        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    partial void OnSelectedAreaChanged(SimulationArea value)
    {
        foreach (var item in NavigationItems) item.IsSelected = item.Area == value;
        OnPropertyChanged(nameof(ActiveViewModel));
        OnPropertyChanged(nameof(IsCpuSelected));
        OnPropertyChanged(nameof(IsSyncSelected));
        OnPropertyChanged(nameof(IsMemorySelected));
        OnPropertyChanged(nameof(IsBankerSelected));
        OnPropertyChanged(nameof(IsCpuMemorySelected));
    }
}
