using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OsSim.Avalonia.ViewModels;

namespace OsSim.Avalonia.Views;

public partial class CpuMemoryView : UserControl
{
    public CpuMemoryView() => InitializeComponent();

    private async void ExportBenchmarkCsv(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CpuMemoryViewModel vm) return;
        if (!vm.HasBenchmarkRows) { vm.SetBenchmarkStatus("Chạy benchmark trước khi xuất."); return; }
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null) { vm.SetBenchmarkStatus("Không truy cập được bộ chọn file Avalonia."); return; }
        try
        {
            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Xuất kết quả benchmark CSV",
                SuggestedFileName = "benchmark.csv",
                DefaultExtension = "csv",
                FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"], MimeTypes = ["text/csv"] }]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync(vm.GetBenchmarkCsv());
            vm.SetBenchmarkStatus($"Đã xuất {file.Name}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.SetBenchmarkStatus($"Không thể xuất CSV: {ex.Message}");
        }
    }
}
