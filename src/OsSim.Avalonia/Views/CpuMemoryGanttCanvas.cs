using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OsSim.Avalonia.Themes;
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

    private static readonly Color[] ProcessColorsLight =
    [
        Color.FromRgb(0x4F, 0x46, 0xE5),
        Color.FromRgb(0x0E, 0x74, 0x90),
        Color.FromRgb(0x93, 0x33, 0xEA),
        Color.FromRgb(0xB4, 0x53, 0x09),
        Color.FromRgb(0x15, 0x80, 0x3D),
        Color.FromRgb(0x1D, 0x4E, 0xD8)
    ];

    private static readonly Color[] ProcessColorsDark =
    [
        Color.FromRgb(0x81, 0x8C, 0xF8),
        Color.FromRgb(0x22, 0xD3, 0xEE),
        Color.FromRgb(0xC0, 0x84, 0xFC),
        Color.FromRgb(0xFB, 0xBF, 0x24),
        Color.FromRgb(0x4A, 0xDE, 0x80),
        Color.FromRgb(0x60, 0xA5, 0xFA)
    ];

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AppTheme.ThemeChanged += OnThemeChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        AppTheme.ThemeChanged -= OnThemeChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnThemeChanged() => InvalidateVisual();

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
        var dark = AppTheme.IsDark;
        var palette = dark ? ProcessColorsDark : ProcessColorsLight;
        var pidColors = pidOrder.Select((id, i) => (id, color: palette[i % palette.Length]))
            .ToDictionary(x => x.id, x => x.color, StringComparer.Ordinal);

        // Background track + grid lines
        var gridPen = new Pen(new SolidColorBrush(dark ? Color.FromRgb(0x2A, 0x33, 0x4B) : Color.FromRgb(0xDC, 0xE2, 0xF0)), 1);
        var labelMuted = dark ? Color.FromRgb(0x9A, 0xA8, 0xC7) : Color.FromRgb(0x52, 0x60, 0x7A);
        var textPrimary = dark ? Color.FromRgb(0xEE, 0xF2, 0xFF) : Color.FromRgb(0x0F, 0x17, 0x2A);
        var bestFg = dark ? Color.FromRgb(0x34, 0xD3, 0x99) : Color.FromRgb(0x04, 0x78, 0x57);
        var trackBg = dark ? Color.FromRgb(0x1B, 0x22, 0x34) : Color.FromRgb(0xE8, 0xED, 0xF5);
        var segTextOnAccent = dark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White;

        var tickCount = Math.Max(2, Math.Min(14, (int)(plotW / 54)));
        var step = Math.Max(1m, Math.Ceiling(axisEnd / tickCount));
        for (var t = 0m; t <= axisEnd; t += step)
        {
            var x = left + (double)t * scale;
            dc.DrawLine(gridPen, new Point(x, 2), new Point(x, axisBottom));
            DrawText(dc, t.ToString("0.##", CultureInfo.InvariantCulture), x - 5, axisBottom + 6, 10, labelMuted, FontWeight.SemiBold);
        }

        dc.DrawLine(new Pen(new SolidColorBrush(dark ? Color.FromRgb(0x3B, 0x46, 0x66) : Color.FromRgb(0x94, 0xA3, 0xB8)), 1.2),
            new Point(left, axisBottom), new Point(left + plotW, axisBottom));

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var y = 6 + i * rowH;

            // Variant row label
            DrawText(dc, row.Variant, 4, y + 4, 11.5,
                row.IsBestFault ? bestFg : textPrimary,
                FontWeight.Bold);

            // Track background
            dc.DrawRectangle(new SolidColorBrush(trackBg), null,
                new Rect(left, y, plotW, barH), 6, 6);

            foreach (var seg in row.Gantt)
            {
                var x = left + (double)seg.Start * scale;
                var w = Math.Max(2, (double)seg.Duration * scale - 1);
                var (fill, fg, label) = seg.Kind switch
                {
                    GanttSegmentKind.Execution => (pidColors.GetValueOrDefault(seg.ProcessId!, palette[0]), segTextOnAccent, seg.ProcessId!),
                    GanttSegmentKind.ContextSwitch => (dark ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xD9, 0x77, 0x06), segTextOnAccent, "CS"),
                    GanttSegmentKind.IoWait => (dark ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x25, 0x63, 0xEB), segTextOnAccent, "I/O"),
                    _ => (dark ? Color.FromRgb(0x25, 0x2E, 0x42) : Color.FromRgb(0xDF, 0xE5, 0xEE), labelMuted, "Rỗi")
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
