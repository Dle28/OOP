using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Wpf.Views;

/// <summary>
/// Renders a multi-row aligned Gantt chart comparing CPU scheduling algorithms on the same process table.
/// Draws a calibrated time ruler along the bottom axis.
/// </summary>
public sealed class CpuComparisonGantt : FrameworkElement
{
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
        return new Size(double.IsInfinity(availableSize.Width) ? 700 : availableSize.Width, Math.Max(80, rows * 32 + 44));
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        if (Comparison is not { Succeeded: true, AxisEnd: > 0 } cmp)
        {
            return;
        }

        const double left = 96;
        var plotWidth = ActualWidth - left - 20;
        if (plotWidth <= 0) return;

        var scale = plotWidth / (double)cmp.AxisEnd;
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(0xDA, 0xDD, 0xEF)), 1);
        var axisBottom = cmp.Rows.Count * 32 + 4;

        // Build stable process color map
        var pidList = cmp.Rows.SelectMany(r => r.Metrics.Processes.Select(p => p.ProcessId)).Distinct(StringComparer.Ordinal).ToList();
        var pidColors = pidList.Select((id, i) => (id, brush: ProcessBrushes[i % ProcessBrushes.Length]))
            .ToDictionary(x => x.id, x => x.brush, StringComparer.Ordinal);

        // Draw vertical tick grid and bottom ruler labels
        var maxTicks = Math.Max(4, Math.Min(16, (int)(plotWidth / 52)));
        var step = Math.Max(1m, Math.Ceiling(cmp.AxisEnd / maxTicks));
        for (var t = 0m; t <= cmp.AxisEnd; t += step)
        {
            var x = left + (double)t * scale;
            drawing.DrawLine(gridPen, new Point(x, 4), new Point(x, axisBottom));
            DrawLabel(drawing, t.ToString("0.##", CultureInfo.InvariantCulture), x - 5, axisBottom + 4, Brushes.DimGray, 10);
        }

        drawing.DrawLine(new Pen(Brushes.SlateGray, 1), new Point(left, axisBottom), new Point(left + plotWidth, axisBottom));

        for (var i = 0; i < cmp.Rows.Count; i++)
        {
            var row = cmp.Rows[i];
            var y = 6 + i * 32;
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
                var w = Math.Max(1.5, (double)seg.Duration * scale);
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
