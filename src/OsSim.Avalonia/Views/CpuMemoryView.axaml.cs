using Avalonia.Interactivity;
using Avalonia.Controls;
namespace OsSim.Avalonia.Views;
public partial class CpuMemoryView : UserControl
{
    public CpuMemoryView() => InitializeComponent();
    internal Control ReportControl => CpuMemoryReport;
    private MainWindow? Host => TopLevel.GetTopLevel(this) as MainWindow;
    private void OnOpenCpuMemoryJson(object? sender, RoutedEventArgs e) => Host?.OnOpenCpuMemoryJson(sender, e);
    private void OnSaveCpuMemoryJson(object? sender, RoutedEventArgs e) => Host?.OnSaveCpuMemoryJson(sender, e);
    private void OnExportCpuMemoryCsv(object? sender, RoutedEventArgs e) => Host?.OnExportCpuMemoryCsv(sender, e);
    private void OnCapturePng(object? sender, RoutedEventArgs e) => Host?.OnCapturePng(sender, e);
}
