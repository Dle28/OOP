using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Wpf.Views;

/// <summary>
/// Renders a multi-row aligned Gantt chart comparing CPU scheduling algorithms on the same process table.
/// Draws a calibrated time ruler along the bottom axis.
/// </summary>
public sealed class CpuComparisonGantt : FrameworkElement
{
    private const double LabelWidth = 100;
    private const double RightPadding = 20;
    private const double PixelsPerTimeUnit = 34;
    private const double MaxImageWidth = 32000;

    public static readonly DependencyProperty ComparisonProperty = DependencyProperty.Register(
        nameof(Comparison), typeof(CpuComparisonResult), typeof(CpuComparisonGantt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    private static readonly Brush[] ProcessBrushes =
    [
        new SolidColorBrush(Color.FromRgb(0x51, 0x48, 0xD8)),
        new SolidColorBrush(Color.FromRgb(0x00, 0x6D, 0x77)),
        new SolidColorBrush(Color.FromRgb(0x95, 0x51, 0x96)),
        new SolidColorBrush(Color.FromRgb(0xA8, 0x5A, 0x12)),
        new SolidColorBrush(Color.FromRgb(0x34, 0x6B, 0x48)),
        new SolidColorBrush(Color.FromRgb(0x31, 0x5F, 0x9B))
    ];

    public CpuComparisonResult? Comparison
    {
        get => (CpuComparisonResult?)GetValue(ComparisonProperty);
        set => SetValue(ComparisonProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var rows = Comparison?.Rows.Count ?? 0;
        return new Size(ChartWidth(Comparison), Math.Max(92, rows * 36 + 56));
    }

    public static byte[] RenderPng(CpuComparisonResult comparison)
    {
        if (!comparison.Succeeded || comparison.Rows.Count == 0 || comparison.AxisEnd <= 0)
            throw new ArgumentException("Không có Gantt hợp lệ để xuất PNG.", nameof(comparison));

        var width = ChartWidth(comparison);
        var height = Math.Max(92, comparison.Rows.Count * 36 + 56);
        var chart = new CpuComparisonGantt { Comparison = comparison, Width = width, Height = height };
        chart.Measure(new Size(width, height));
        chart.Arrange(new Rect(0, 0, width, height));
        chart.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling((double)height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(chart);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static double ChartWidth(CpuComparisonResult? comparison)
    {
        var axis = comparison?.AxisEnd ?? 0m;
        var plot = Math.Clamp((double)axis * PixelsPerTimeUnit, 700, MaxImageWidth - LabelWidth - RightPadding);
        return LabelWidth + plot + RightPadding;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (Comparison is not { Succeeded: true, AxisEnd: > 0 } cmp)
        {
            return;
        }

        const double left = LabelWidth;
        var plotWidth = ActualWidth - left - RightPadding;
        if (plotWidth <= 0) return;

        var scale = plotWidth / (double)cmp.AxisEnd;
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(0xDA, 0xDD, 0xEF)), 1);
        var rowHeight = 36;
        var axisBottom = cmp.Rows.Count * rowHeight + 8;

        // Build stable process color map
        var pidList = cmp.Rows.SelectMany(r => r.Metrics.Processes.Select(p => p.ProcessId)).Distinct(StringComparer.Ordinal).ToList();
        var pidColors = pidList.Select((id, i) => (id, brush: ProcessBrushes[i % ProcessBrushes.Length]))
            .ToDictionary(x => x.id, x => x.brush, StringComparer.Ordinal);

        // Draw vertical tick grid and bottom ruler labels
        var maxTicks = Math.Max(4, Math.Min(24, (int)(plotWidth / 64)));
        var step = Math.Max(0.1m, Math.Ceiling(cmp.AxisEnd / maxTicks));
        decimal lastTick = -1m;
        for (var t = 0m; ; t += step)
        {
            if (t > cmp.AxisEnd) break;
            var x = left + (double)t * scale;
            drawing.DrawLine(gridPen, new Point(x, 4), new Point(x, axisBottom));
            DrawLabel(drawing, t.ToString("0.##", CultureInfo.InvariantCulture), x - 5, axisBottom + 4, Brushes.DimGray, 10);
            lastTick = t;
            if (cmp.AxisEnd - t < step) break;
        }
        if (lastTick < cmp.AxisEnd)
        {
            var x = left + plotWidth;
            drawing.DrawLine(gridPen, new Point(x, 4), new Point(x, axisBottom));
            DrawLabel(drawing, cmp.AxisEnd.ToString("0.##", CultureInfo.InvariantCulture), x - 5, axisBottom + 4, Brushes.DimGray, 10);
        }

        drawing.DrawLine(new Pen(Brushes.SlateGray, 1), new Point(left, axisBottom), new Point(left + plotWidth, axisBottom));

        for (var i = 0; i < cmp.Rows.Count; i++)
        {
            var row = cmp.Rows[i];
            var y = 8 + i * rowHeight;
            DrawLabel(drawing, row.Label, 4, y + 3, Brushes.Black, 11.5, FontWeights.SemiBold);

            foreach (var seg in row.GanttSegments)
            {
                var brush = seg.Kind switch
                {
                    GanttSegmentKind.Execution => pidColors.GetValueOrDefault(seg.ProcessId!, ProcessBrushes[0]),
                    GanttSegmentKind.ContextSwitch => new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06)),
                    GanttSegmentKind.IoWait => new SolidColorBrush(Color.FromRgb(0x5C, 0x85, 0xC2)),
                    _ => new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0))
                };
                var fg = seg.Kind == GanttSegmentKind.Idle ? Brushes.DimGray : Brushes.White;
                var label = seg.Kind switch
                {
                    GanttSegmentKind.Execution => seg.ProcessId!,
                    GanttSegmentKind.ContextSwitch => "CS",
                    GanttSegmentKind.IoWait => "I/O",
                    _ => "Rỗi"
                };
                var x = left + (double)seg.Start * scale;
                var w = (double)seg.Duration * scale;
                drawing.DrawRoundedRectangle(brush, null, new Rect(x, y, w, 22), 3, 3);
                var ft = Format(label, fg, 10, FontWeights.SemiBold);
                if (ft.Width + 6 <= w)
                {
                    drawing.DrawText(ft, new Point(x + (w - ft.Width) / 2, y + 4));
                }
            }
        }
    }

    private void DrawLabel(DrawingContext dc, string text, double x, double y, Brush brush, double size, FontWeight? weight = null) =>
        dc.DrawText(Format(text, brush, size, weight ?? FontWeights.Normal), new Point(x, y));

    private FormattedText Format(string text, Brush brush, double size, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
