using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OsSim.Application;

namespace OsSim.Wpf.Views;

public partial class SimulationExportBar : UserControl
{
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(string), typeof(SimulationExportBar), new PropertyMetadata("default", OnTargetChanged));

    private ISimulationExportContext? _context;
    private INotifyPropertyChanged? _notifier;

    public SimulationExportBar()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachContext();
    }

    public string Target
    {
        get => (string)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    private static void OnTargetChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e) =>
        ((SimulationExportBar)dependencyObject).UpdateButtons();

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e) => AttachContext();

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
        var canExport = _context?.CanExportResult(Target) == true;
        if (CsvButton is not null) CsvButton.IsEnabled = canExport;
        if (JsonButton is not null) JsonButton.IsEnabled = canExport;
        if (PngButton is not null) PngButton.IsEnabled = canExport;
    }

    private void ExportCsv(object sender, RoutedEventArgs e) => ExportText("CSV", "csv", "text/csv", SimulationResultExportService.ToCsv);
    private void ExportJson(object sender, RoutedEventArgs e) => ExportText("JSON", "json", "application/json", SimulationResultExportService.ToJson);

    private void ExportText(string format, string extension, string mimeType, Func<SimulationExportData, string> serialize)
    {
        if (!TryCapture(out var data)) return;
        var dialog = new SaveFileDialog
        {
            Title = $"Xuất kết quả {data!.Title} thành {format}",
            FileName = $"{data.Module}-result.{extension}",
            Filter = $"{format} (*.{extension})|*.{extension}"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, serialize(data), new System.Text.UTF8Encoding(false));
            _context!.SetExportStatus($"Đã xuất {Path.GetFileName(dialog.FileName)}.");
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            _context!.SetExportStatus($"Không thể xuất {format}: {ex.Message}");
        }
    }

    private void ExportPng(object sender, RoutedEventArgs e)
    {
        if (!TryCapture(out var data)) return;
        var dialog = new SaveFileDialog
        {
            Title = $"Xuất hình kết quả {data!.Title}",
            FileName = $"{data.Module}-result.png",
            Filter = "PNG (*.png)|*.png"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, SimulationExportPngRenderer.Render(data));
            _context!.SetExportStatus($"Đã xuất {Path.GetFileName(dialog.FileName)}.");
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            _context!.SetExportStatus($"Không thể xuất PNG: {ex.Message}");
        }
    }

    private bool TryCapture(out SimulationExportData? data)
    {
        data = null;
        if (_context is null)
        {
            return false;
        }
        if (!_context.TryCaptureExportData(Target, out data, out var error))
        {
            _context.SetExportStatus(error ?? "Chưa có kết quả hợp lệ để xuất.");
            return false;
        }
        return true;
    }

    private static bool IsExpectedFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException;
}
