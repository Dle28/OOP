using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OsSim.Domain.Cpu;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf.Views;

public sealed class CpuMemoryGantt : FrameworkElement
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
        nameof(Model), typeof(CpuMemoryOverviewModel), typeof(CpuMemoryGantt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public CpuMemoryOverviewModel? Model
    {
        get => (CpuMemoryOverviewModel?)GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        const double left = 104;
        var plotWidth = ActualWidth - left - 24;
        if (Model is not { AxisEnd: > 0 } model || plotWidth <= 0)
        {
            return;
        }

        var processColors = model.Legend.ToDictionary(item => item.Label, item => item.Color, StringComparer.Ordinal);
        var scale = plotWidth / (double)model.AxisEnd;
        var gridPen = new Pen(Brushes.LightGray, 1);
        for (var i = 0; i <= 4; i++)
        {
            var time = model.AxisEnd * i / 4;
            var x = left + (double)time * scale;
            drawing.DrawLine(gridPen, new Point(x, 4), new Point(x, 120));
            Label(drawing, time.ToString("0.##", CultureInfo.InvariantCulture), x, 123, Brushes.DimGray);
        }

        for (var i = 0; i < model.Rows.Count; i++)
        {
            var row = model.Rows[i];
            var y = 6 + i * 28;
            Label(drawing, row.Variant, 0, y, Brushes.Black);
            foreach (var segment in row.Gantt)
            {
                var color = segment.Kind switch
                {
                    GanttSegmentKind.Execution => processColors[segment.ProcessId!],
                    GanttSegmentKind.ContextSwitch => Brushes.DarkViolet,
                    _ => Brushes.Gray
                };
                var label = segment.Kind switch
                {
                    GanttSegmentKind.Execution => segment.ProcessId!,
                    GanttSegmentKind.ContextSwitch => "CS",
                    _ => "Rỗi"
                };
                var x = left + (double)segment.Start * scale;
                var width = (double)segment.Duration * scale;
                drawing.DrawRectangle(color, null, new Rect(x, y, width, 19));
                var text = Format(label, Brushes.White);
                if (text.Width + 6 <= width)
                {
                    drawing.DrawText(text, new Point(x + 3, y + 1));
                }
            }
        }

        Label(drawing, "Thời gian ảo (tick)", left, 146, Brushes.DimGray);
    }

    private void Label(DrawingContext drawing, string label, double x, double y, Brush brush) =>
        drawing.DrawText(Format(label, brush), new Point(x, y));

    private FormattedText Format(string text, Brush brush) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12,
            brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
