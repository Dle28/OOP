using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia.Views;

public partial class ScenarioSetupControl : UserControl
{
    public ScenarioSetupControl() => InitializeComponent();

    private void ImportCpuJson(object? sender, RoutedEventArgs e) =>
        ImportJson(vm => vm.Cpu.ImportScenarioJson, status => { if (DataContext is MainWindowViewModel m) m.Cpu.StatusText = status; });
    private void ExportCpuJson(object? sender, RoutedEventArgs e) =>
        ExportJson("cpu-scenario.json",
            () => DataContext is MainWindowViewModel m && m.Cpu.TryExportScenarioJson(out var j, out var err) ? (j, err) : (null, "Không xuất được kịch bản CPU."),
            status => { if (DataContext is MainWindowViewModel m) m.Cpu.StatusText = status; });

    private void ImportSyncJson(object? sender, RoutedEventArgs e) =>
        ImportJson(vm => vm.Synchronization.ImportScenarioJson, status => { if (DataContext is MainWindowViewModel m) m.Synchronization.StatusText = status; });
    private void ExportSyncJson(object? sender, RoutedEventArgs e) =>
        ExportJson("sync-scenario.json",
            () => DataContext is MainWindowViewModel m && m.Synchronization.TryExportScenarioJson(out var j, out var err) ? (j, err) : (null, "Không xuất được kịch bản Đồng bộ."),
            status => { if (DataContext is MainWindowViewModel m) m.Synchronization.StatusText = status; });

    private void ImportMemoryJson(object? sender, RoutedEventArgs e) =>
        ImportJson(vm => vm.Memory.ImportScenarioJson, status => { if (DataContext is MainWindowViewModel m) m.Memory.StatusText = status; });
    private void ExportMemoryJson(object? sender, RoutedEventArgs e) =>
        ExportJson("memory-scenario.json",
            () => DataContext is MainWindowViewModel m && m.Memory.TryExportScenarioJson(out var j, out var err) ? (j, err) : (null, "Không xuất được kịch bản Bộ nhớ."),
            status => { if (DataContext is MainWindowViewModel m) m.Memory.StatusText = status; });

    private void ImportBankerJson(object? sender, RoutedEventArgs e) =>
        ImportJson(vm => vm.ResourceAllocation.ImportScenarioJson, status => { if (DataContext is MainWindowViewModel m) m.ResourceAllocation.StatusText = status; });
    private void ExportBankerJson(object? sender, RoutedEventArgs e) =>
        ExportJson("banker-scenario.json",
            () => DataContext is MainWindowViewModel m && m.ResourceAllocation.TryExportScenarioJson(out var j, out var err) ? (j, err) : (null, "Không xuất được kịch bản Banker."),
            status => { if (DataContext is MainWindowViewModel m) m.ResourceAllocation.StatusText = status; });

    private async void ImportJson(Func<MainWindowViewModel, Action<string>> applyFactory, Action<string> setStatus)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null) { setStatus("Không truy cập được bộ chọn file Avalonia."); return; }
        try
        {
            var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Mở kịch bản JSON",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"], MimeTypes = ["application/json"] }]
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var json = await reader.ReadToEndAsync();
            applyFactory(vm)(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            setStatus($"Không thể mở JSON: {ex.Message}");
        }
    }

    private async void ExportJson(string suggestedName, Func<(string? Json, string? Error)> build, Action<string> setStatus)
    {
        var (json, error) = build();
        if (json is null) { if (error is not null) setStatus(error); return; }
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null) { setStatus("Không truy cập được bộ chọn file Avalonia."); return; }
        try
        {
            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Xuất kịch bản JSON",
                SuggestedFileName = suggestedName,
                DefaultExtension = "json",
                FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"], MimeTypes = ["application/json"] }]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(json);
            setStatus($"Đã xuất {file.Name}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            setStatus($"Không thể xuất JSON: {ex.Message}");
        }
    }
}
