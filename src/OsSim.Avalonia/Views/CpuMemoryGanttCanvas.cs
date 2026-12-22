using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OsSim.Avalonia.ViewModels;
using OsSim.Domain.Cpu;

namespace OsSim.Avalonia.Views;

/// <summary>
/// Renders all 4 CPU→Memory policy combinations aligned on a single virtual-time axis
/// with a calibrated tick ruler along the bottom so learners immediately see how scheduling
/// order (FCFS vs RR) drives page access order, context switches, and total finish time.
/// </summary>
public sealed class CpuMemoryGanttCanvas : Control
{
    public static readonly StyledProperty<IReadOnlyList<CpuMemoryCardModel>?> RowsProperty =
        AvaloniaProperty.Register<CpuMemoryGanttCanvas, IReadOnlyList<CpuMemoryCardModel>?>(nameof(Rows));

    public static readonly StyledProperty<decimal> AxisEndProperty =
        AvaloniaProperty.Register<CpuMemoryGanttCanvas, decimal>(nameof(AxisEnd), 1m);

    private static readonly Color[] ProcessColors =
    [
        Color.FromRgb(0x51, 0x48, 0xD8),
        Color.FromRgb(0x00, 0x6D, 0x77),
        Color.FromRgb(0x95, 0x51, 0x96),
        Color.FromRgb(0xA8, 0x5A, 0x12),
        Color.FromRgb(0x34, 0x6B, 0x48),
        Color.FromRgb(0x31, 0x5F, 0x9B)
    ];

    static CpuMemoryGanttCanvas()
    {
        AffectsRender<CpuMemoryGanttCanvas>(RowsProperty, AxisEndProperty);
        AffectsMeasure<CpuMemoryGanttCanvas>(RowsProperty);
    }

    public IReadOnlyList<CpuMemoryCardModel>? Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public decimal AxisEnd
    {
        get => GetValue(AxisEndProperty);
        set => SetValue(AxisEndProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = Rows?.Count ?? 4;
        var w = double.IsInfinity(availableSize.Width) ? 720 : Math.Max(460, availableSize.Width);
        return new Size(w, Math.Max(140, count * 36 + 38));
    }

    public override void Render(DrawingContext dc)
    {
        base.Render(dc);
        var rows = Rows;
        if (rows is null || rows.Count == 0) return;

        var axisEnd = Math.Max(1m, AxisEnd);
        const double left = 112;
        const double rightPad = 20;
        const double rowH = 36;
        const double barH = 24;
        var plotW = Math.Max(200, Bounds.Width - left - rightPad);
        var scale = plotW / (double)axisEnd;
        var axisBottom = rows.Count * rowH + 2;

        // Build stable PID color map
        var pidOrder = rows.SelectMany(r => r.Gantt)
            .Where(s => s.ProcessId is not null)
            .Select(s => s.ProcessId!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var pidColors = pidOrder.Select((id, i) => (id, color: ProcessColors[i % ProcessColors.Length]))
            .ToDictionary(x => x.id, x => x.color, StringComparer.Ordinal);

        // Background track + grid lines
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(0xDC, 0xE2, 0xF2)), 1);
        var tickCount = Math.Max(2, Math.Min(14, (int)(plotW / 54)));
        var step = Math.Max(1m, Math.Ceiling(axisEnd / tickCount));
        for (var t = 0m; t <= axisEnd; t += step)
        {
            var x = left + (double)t * scale;
            dc.DrawLine(gridPen, new Point(x, 2), new Point(x, axisBottom));
            DrawText(dc, t.ToString("0.##", CultureInfo.InvariantCulture), x - 5, axisBottom + 6, 10, Color.FromRgb(0x5F, 0x6B, 0x85), FontWeight.SemiBold);
        }

        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), 1.2),
            new Point(left, axisBottom), new Point(left + plotW, axisBottom));

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var y = 6 + i * rowH;

            // Variant row label
            DrawText(dc, row.Variant, 4, y + 4, 11.5,
                row.IsBestFault ? Color.FromRgb(0x05, 0x7A, 0x55) : Color.FromRgb(0x11, 0x18, 0x27),
                FontWeight.Bold);

            // Track background
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)), null,
                new Rect(left, y, plotW, barH), 6, 6);

            foreach (var seg in row.Gantt)
            {
                var x = left + (double)seg.Start * scale;
                var w = Math.Max(2, (double)seg.Duration * scale - 1);
                var (fill, fg, label) = seg.Kind switch
                {
                    GanttSegmentKind.Execution => (pidColors.GetValueOrDefault(seg.ProcessId!, ProcessColors[0]), Colors.White, seg.ProcessId!),
                    GanttSegmentKind.ContextSwitch => (Color.FromRgb(0xD9, 0x77, 0x06), Colors.White, "CS"),
                    GanttSegmentKind.IoWait => (Color.FromRgb(0x3F, 0x6D, 0xB0), Colors.White, "I/O"),
                    _ => (Color.FromRgb(0xE2, 0xE8, 0xF0), Color.FromRgb(0x47, 0x55, 0x69), "Rỗi")
                };

                dc.DrawRectangle(new SolidColorBrush(fill), null, new Rect(x, y, w, barH), 5, 5);
                var ft = Format(label, 10, fg, FontWeight.Bold);
                if (ft.Width + 6 <= w)
                {
                    dc.DrawText(ft, new Point(x + (w - ft.Width) / 2, y + (barH - ft.Height) / 2));
                }
            }
        }
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, double size, Color color, FontWeight weight) =>
        dc.DrawText(Format(text, size, color, weight), new Point(x, y));

    private static FormattedText Format(string text, double size, Color color, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, weight), size, new SolidColorBrush(color));
}
