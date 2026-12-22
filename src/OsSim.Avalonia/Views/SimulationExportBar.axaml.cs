using System.ComponentModel;
using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OsSim.Application;

namespace OsSim.Avalonia.Views;

public partial class SimulationExportBar : UserControl
{
    private ISimulationExportContext? _context;
    private INotifyPropertyChanged? _notifier;

    public SimulationExportBar()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => AttachContext();
        DataContextChanged += (_, _) => AttachContext();
    }

    public string Target { get; set; } = "default";

    private void AttachContext()
    {
        if (_notifier is not null) _notifier.PropertyChanged -= OnContextPropertyChanged;
        _context = DataContext as ISimulationExportContext;
        _notifier = DataContext as INotifyPropertyChanged;
        if (_notifier is not null) _notifier.PropertyChanged += OnContextPropertyChanged;
        UpdateButtons();
    }

    private void OnContextPropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons()
    {
        var enabled = _context?.CanExportResult(Target) == true;
        this.FindControl<Button>("CsvButton")?.IsEnabled = enabled;
        this.FindControl<Button>("JsonButton")?.IsEnabled = enabled;
        this.FindControl<Button>("PngButton")?.IsEnabled = enabled;
    }

    private void ExportCsv(object? sender, RoutedEventArgs e) => ExportText("CSV", "csv", "text/csv", SimulationResultExportService.ToCsv);
    private void ExportJson(object? sender, RoutedEventArgs e) => ExportText("JSON", "json", "application/json", SimulationResultExportService.ToJson);

    private async void ExportText(string format, string extension, string mimeType, Func<SimulationExportData, string> serialize)
    {
        if (!TryCapture(out var data)) return;
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null) { _context!.SetExportStatus("Không truy cập được bộ chọn file Avalonia."); return; }
        try
        {
            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = $"Xuất {data!.Title} thành {format}",
                SuggestedFileName = $"{data.Module}-result.{extension}",
                DefaultExtension = extension,
                FileTypeChoices = [new FilePickerFileType(format) { Patterns = [$"*.{extension}"], MimeTypes = [mimeType] }]
            });
            if (file is null) return;
            var content = serialize(data);
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(content);
            _context!.SetExportStatus($"Đã xuất {file.Name}.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            _context!.SetExportStatus($"Không thể xuất {format}: {ex.Message}");
        }
    }

    private async void ExportPng(object? sender, RoutedEventArgs e)
    {
        if (!TryCapture(out var data)) return;
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null) { _context!.SetExportStatus("Không truy cập được bộ chọn file Avalonia."); return; }
        try
        {
            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = $"Xuất hình {data!.Title}",
                SuggestedFileName = $"{data.Module}-result.png",
                DefaultExtension = "png",
                FileTypeChoices = [new FilePickerFileType("PNG") { Patterns = ["*.png"], MimeTypes = ["image/png"] }]
            });
            if (file is null) return;
            var png = SimulationExportPngRenderer.Render(data);
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(png);
            _context!.SetExportStatus($"Đã xuất {file.Name}.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            _context!.SetExportStatus($"Không thể xuất PNG: {ex.Message}");
        }
    }

    private bool TryCapture(out SimulationExportData? data)
    {
        data = null;
        if (_context is null) return false;
        if (_context.TryCaptureExportData(Target, out data, out var error)) return true;
        _context.SetExportStatus(error ?? "Chưa có kết quả hợp lệ để xuất.");
        return false;
    }

    private static bool IsExpectedFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;
}
