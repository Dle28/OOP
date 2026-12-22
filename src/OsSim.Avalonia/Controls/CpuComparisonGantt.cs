using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using OsSim.Avalonia.Themes;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Avalonia.Controls;

/// <summary>Aligned, horizontally scrollable comparison chart with a shared virtual-time axis.</summary>
public sealed class CpuComparisonGantt : Control
{
    private const double LabelWidth = 104;
    private const double RightPadding = 24;
    private const double PixelsPerTimeUnit = 34;
    private const int MaxBitmapWidth = 32000;

    private static readonly Color[] ProcessColorsLight =
    [
        Color.FromRgb(0x4F, 0x46, 0xE5), Color.FromRgb(0x0E, 0x74, 0x90), Color.FromRgb(0x93, 0x33, 0xEA),
        Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0x15, 0x80, 0x3D), Color.FromRgb(0x1D, 0x4E, 0xD8)
    ];
    private static readonly Color[] ProcessColorsDark =
    [
        Color.FromRgb(0x81, 0x8C, 0xF8), Color.FromRgb(0x22, 0xD3, 0xEE), Color.FromRgb(0xC0, 0x84, 0xFC),
        Color.FromRgb(0xFB, 0xBF, 0x24), Color.FromRgb(0x4A, 0xDE, 0x80), Color.FromRgb(0x60, 0xA5, 0xFA)
    ];

    public static readonly StyledProperty<CpuComparisonResult?> ComparisonProperty =
        AvaloniaProperty.Register<CpuComparisonGantt, CpuComparisonResult?>(nameof(Comparison));

    static CpuComparisonGantt()
    {
        AffectsRender<CpuComparisonGantt>(ComparisonProperty);
        AffectsMeasure<CpuComparisonGantt>(ComparisonProperty);
    }

    public CpuComparisonResult? Comparison
    {
        get => GetValue(ComparisonProperty);
        set => SetValue(ComparisonProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var rows = Comparison?.Rows.Count ?? 0;
        var width = ChartWidth(Comparison);
        if (!double.IsInfinity(availableSize.Width)) width = Math.Max(width, availableSize.Width);
        return new Size(width, Math.Max(94, rows * 38 + 54));
    }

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

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Comparison is { Succeeded: true, AxisEnd: > 0 } comparison)
            DrawChart(context, comparison, Bounds.Width, Bounds.Height, AppTheme.IsDark);
    }

    public static byte[] RenderPng(CpuComparisonResult comparison)
    {
        if (!comparison.Succeeded || comparison.Rows.Count == 0 || comparison.AxisEnd <= 0)
            throw new ArgumentException("Không có Gantt hợp lệ để xuất PNG.", nameof(comparison));

        var width = ChartWidth(comparison);
        var height = Math.Max(94, comparison.Rows.Count * 38 + 54);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(width), (int)Math.Ceiling((double)height)), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
            DrawChart(context, comparison, width, height, AppTheme.IsDark);
        using var output = new MemoryStream();
        bitmap.Save(output, PngBitmapEncoderOptions.Default);
        return output.ToArray();
    }

    private void OnThemeChanged() => InvalidateVisual();

    private static double ChartWidth(CpuComparisonResult? comparison)
    {
        var plot = Math.Clamp((double)(comparison?.AxisEnd ?? 0m) * PixelsPerTimeUnit, 720, MaxBitmapWidth - LabelWidth - RightPadding);
        return LabelWidth + plot + RightPadding;
    }

    private static void DrawChart(DrawingContext dc, CpuComparisonResult comparison, double width, double height, bool dark)
    {
        if (width <= LabelWidth + RightPadding || comparison.AxisEnd <= 0) return;
        const double rowHeight = 38;
        const double barHeight = 25;
        const double top = 8;
        var plotWidth = width - LabelWidth - RightPadding;
        var scale = plotWidth / (double)comparison.AxisEnd;
        var axisBottom = top + comparison.Rows.Count * rowHeight + 6;

        var pidOrder = comparison.Rows.SelectMany(row => row.Metrics.Processes)
            .Select(process => process.ProcessId).Distinct(StringComparer.Ordinal).ToArray();
        var palette = dark ? ProcessColorsDark : ProcessColorsLight;
        var pidColors = pidOrder.Select((id, index) => (id, color: palette[index % palette.Length]))
            .ToDictionary(item => item.id, item => item.color, StringComparer.Ordinal);
        var gridColor = dark ? Color.FromRgb(0x2A, 0x33, 0x4B) : Color.FromRgb(0xDC, 0xE2, 0xF0);
        var textColor = dark ? Color.FromRgb(0xEE, 0xF2, 0xFF) : Color.FromRgb(0x0F, 0x17, 0x2A);
        var mutedColor = dark ? Color.FromRgb(0x9A, 0xA8, 0xC7) : Color.FromRgb(0x52, 0x60, 0x7A);
        var trackColor = dark ? Color.FromRgb(0x1B, 0x22, 0x34) : Color.FromRgb(0xE8, 0xED, 0xF5);
        var gridPen = new Pen(new SolidColorBrush(gridColor), 1);

        dc.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x16, 0x1C, 0x2C) : Colors.White), null, new Rect(0, 0, width, height));
        var tickCount = Math.Max(4, Math.Min(24, (int)(plotWidth / 68)));
        var tickStep = Math.Max(0.1m, Math.Ceiling(comparison.AxisEnd / (decimal)tickCount));
        decimal lastTick = -1m;
        for (var tick = 0m; ; tick += tickStep)
        {
            if (tick > comparison.AxisEnd) break;
            DrawTick(dc, tick, LabelWidth + (double)tick * scale, axisBottom, gridPen, mutedColor);
            lastTick = tick;
            if (comparison.AxisEnd - tick < tickStep) break;
        }
        if (lastTick < comparison.AxisEnd)
            DrawTick(dc, comparison.AxisEnd, LabelWidth + plotWidth, axisBottom, gridPen, mutedColor);
        dc.DrawLine(new Pen(new SolidColorBrush(mutedColor), 1.2), new Point(LabelWidth, axisBottom), new Point(LabelWidth + plotWidth, axisBottom));

        for (var index = 0; index < comparison.Rows.Count; index++)
        {
            var row = comparison.Rows[index];
            var y = top + index * rowHeight;
            DrawText(dc, row.Label, 4, y + 4, 11.5, textColor, FontWeight.Bold);
            dc.DrawRectangle(new SolidColorBrush(trackColor), null, new Rect(LabelWidth, y, plotWidth, barHeight), 5, 5);

            foreach (var segment in row.GanttSegments)
            {
                var (fill, foreground, label) = segment.Kind switch
                {
                    GanttSegmentKind.Execution => (pidColors.GetValueOrDefault(segment.ProcessId!, palette[0]), dark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White, segment.ProcessId!),
                    GanttSegmentKind.ContextSwitch => (dark ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xD9, 0x77, 0x06), dark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White, "CS"),
                    GanttSegmentKind.IoWait => (dark ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x25, 0x63, 0xEB), dark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White, "I/O"),
                    _ => (dark ? Color.FromRgb(0x25, 0x2E, 0x42) : Color.FromRgb(0xDF, 0xE5, 0xEE), mutedColor, "Rỗi")
                };
                var x = LabelWidth + (double)segment.Start * scale;
                var segmentWidth = (double)segment.Duration * scale;
                dc.DrawRectangle(new SolidColorBrush(fill), null,
                    new Rect(x, y, Math.Min(segmentWidth, LabelWidth + plotWidth - x), barHeight), 4, 4);
                var formatted = Format(label, 10, foreground, FontWeight.Bold);
                if (formatted.Width + 6 <= segmentWidth)
                    dc.DrawText(formatted, new Point(x + (segmentWidth - formatted.Width) / 2, y + (barHeight - formatted.Height) / 2));
            }
        }
    }

    private static void DrawTick(DrawingContext dc, decimal value, double x, double axisBottom, Pen pen, Color muted)
    {
        dc.DrawLine(pen, new Point(x, 4), new Point(x, axisBottom));
        DrawText(dc, value.ToString("0.##", CultureInfo.InvariantCulture), x - 7, axisBottom + 6, 9.5, muted, FontWeight.SemiBold);
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, double size, Color color, FontWeight weight) =>
        dc.DrawText(Format(text, size, color, weight), new Point(x, y));

    private static FormattedText Format(string text, double size, Color color, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, weight), size, new SolidColorBrush(color));
}
