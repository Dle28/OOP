using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closing += (_, _) => (DataContext as MainWindowViewModel)?.Dispose();
    }

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext!;

    internal async void OnOpenCpuMemoryJson(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open CPU–Memory scenario",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            ViewModel.LoadCpuMemoryJson(await reader.ReadToEndAsync());
        }
        catch (IOException error) { ViewModel.ReportFileError(error.Message); }
        catch (UnauthorizedAccessException error) { ViewModel.ReportFileError(error.Message); }
    }

    internal async void OnSaveCpuMemoryJson(object? sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save CPU–Memory scenario",
                SuggestedFileName = "cpu-memory-scenario.json",
                FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(ViewModel.GetCpuMemoryScenarioJson());
        }
        catch (IOException error) { ViewModel.ReportFileError(error.Message); }
        catch (UnauthorizedAccessException error) { ViewModel.ReportFileError(error.Message); }
    }

    internal async void OnExportCpuMemoryCsv(object? sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export CPU–Memory trace",
                SuggestedFileName = "cpu-memory-trace.csv",
                FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"] }]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(ViewModel.GetCpuMemoryCsv());
        }
        catch (IOException error) { ViewModel.ReportFileError(error.Message); }
        catch (UnauthorizedAccessException error) { ViewModel.ReportFileError(error.Message); }
    }

    internal async void OnCapturePng(object? sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Capture current simulation view",
                SuggestedFileName = "os-simulation-view.png",
                FileTypeChoices = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }]
            });
            if (file is null) return;
            var pngBytes = await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var target = sender is Control control ? control.FindAncestorOfType<OsSim.Avalonia.Views.CpuMemoryView>()?.ReportControl ?? this : this;
                var width = Math.Max(1, (int)target.Bounds.Width);
                var height = Math.Max(1, (int)target.Bounds.Height);
                using var bitmap = new RenderTargetBitmap(new PixelSize(width, height));
                bitmap.Render(target);
                using var buffer = new MemoryStream();
                bitmap.Save(buffer, PngBitmapEncoderOptions.Default);
                return buffer.ToArray();
            });
            await using var output = await file.OpenWriteAsync();
            await output.WriteAsync(pngBytes);
        }
        catch (IOException error) { ViewModel.ReportFileError(error.Message); }
        catch (UnauthorizedAccessException error) { ViewModel.ReportFileError(error.Message); }
    }
}
