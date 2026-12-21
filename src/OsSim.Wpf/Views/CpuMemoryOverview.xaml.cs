using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf.Views;

public partial class CpuMemoryOverview : UserControl
{
    public CpuMemoryOverview() => InitializeComponent();

    public static byte[] RenderPng(CpuMemoryOverviewModel model)
    {
        const int width = 1080;
        var visual = new CpuMemoryOverview { DataContext = model, Width = width };
        visual.KpiTable.Rows = model.Rows;
        visual.Measure(new Size(width, double.PositiveInfinity));
        var height = (int)Math.Ceiling(visual.DesiredSize.Height);
        visual.Arrange(new Rect(0, 0, width, height));
        visual.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }
}
