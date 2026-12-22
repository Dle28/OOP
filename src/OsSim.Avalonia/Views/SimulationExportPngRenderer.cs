using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Avalonia.Views;

/// <summary>Framework-specific PNG renderer for Application's shared visual model.</summary>
public static class SimulationExportPngRenderer
{
    private const double Left = 220;
    private const double Right = 32;
    private const double RowHeight = 38;
    private const double MaxBitmapEdge = 12000;
    private const double DefaultWidth = 1800;

    public static byte[] Render(SimulationExportData data)
    {
        var model = SimulationResultExportService.CreateVisualModel(data);
        var timelineHeight = model.TimelineRows.Count == 0 ? 0 : 65 + model.TimelineRows.Count * RowHeight;
        var tableHeight = model.Tables.Sum(table => 46 + table.Rows.Count * 30);
        var height = Math.Ceiling(120 + model.Metrics.Count * 34 + timelineHeight + tableHeight);
        if (height > MaxBitmapEdge) throw new InvalidOperationException("Kết quả quá lớn để kết xuất thành một ảnh PNG an toàn.");
        var width = model.TimelineRows.Count == 0 ? DefaultWidth
            : Math.Min(MaxBitmapEdge, Math.Max(DefaultWidth, Left + Right + Math.Min((double)model.AxisEnd * 34, MaxBitmapEdge - Left - Right)));

        using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(width), (int)Math.Ceiling(height)), new Vector(96, 96));
        using (var dc = bitmap.CreateDrawingContext())
        {
            var dark = OsSim.Avalonia.Themes.AppTheme.IsDark;
            var background = dark ? Color.FromRgb(0x16, 0x1C, 0x2C) : Colors.White;
            var text = dark ? Color.FromRgb(0xEE, 0xF2, 0xFF) : Color.FromRgb(0x0F, 0x17, 0x2A);
            var muted = dark ? Color.FromRgb(0x9A, 0xA8, 0xC7) : Color.FromRgb(0x52, 0x60, 0x7A);
            dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, height));
            DrawText(dc, model.Title, 32, 24, 25, text, FontWeight.Bold);
            var y = 64d;
            foreach (var metric in model.Metrics)
            {
                dc.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x1B, 0x22, 0x34) : Color.FromRgb(0xF1, 0xF4, 0xFA)), null,
                    new Rect(32, y, width - 64, 28), 4, 4);
                DrawText(dc, $"{metric.Label}: {metric.Value}", 42, y + 5, 13, text, FontWeight.SemiBold);
                y += 34;
            }
            if (model.TimelineRows.Count > 0)
            {
                y += 4;
                DrawText(dc, "Timeline", 32, y, 16, text, FontWeight.Bold);
                y += 28;
                DrawTimeline(dc, model, width, ref y, dark, text, muted);
            }
            foreach (var table in model.Tables)
            {
                y += 8;
                DrawText(dc, table.Title, 32, y, 16, text, FontWeight.Bold);
                y += 26;
                DrawTable(dc, table, width, ref y, dark, text);
            }
        }
        using var output = new MemoryStream();
        bitmap.Save(output, PngBitmapEncoderOptions.Default);
        return output.ToArray();
    }

    private static void DrawTimeline(DrawingContext dc, SimulationExportVisualModel model, double width, ref double y, bool dark, Color text, Color muted)
    {
        var axis = Math.Max(0.01m, model.AxisEnd);
        var plotWidth = width - Left - Right;
        var scale = plotWidth / (double)axis;
        var palette = new[] { Color.FromRgb(0x4F, 0x46, 0xE5), Color.FromRgb(0x0E, 0x74, 0x90), Color.FromRgb(0x93, 0x33, 0xEA), Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0x15, 0x80, 0x3D), Color.FromRgb(0x1D, 0x4E, 0xD8) };
        var ids = model.TimelineRows.SelectMany(row => row.Segments).Where(segment => segment.Kind == GanttSegmentKind.Execution).Select(segment => segment.ProcessId!).Distinct(StringComparer.Ordinal).ToArray();
        var pidColors = ids.Select((id, index) => (id, color: palette[index % palette.Length])).ToDictionary(pair => pair.id, pair => pair.color, StringComparer.Ordinal);
        var tickPen = new Pen(new SolidColorBrush(dark ? Color.FromRgb(0x2A, 0x33, 0x4B) : Color.FromRgb(0xD8, 0xDE, 0xEA)), 1);
        var tickCount = Math.Clamp((int)(plotWidth / 90), 4, 28);
        var step = Math.Max(0.1m, decimal.Ceiling(axis / tickCount));
        for (var tick = 0m; ; tick += step)
        {
            if (tick > axis) break;
            var x = Left + (double)tick * scale;
            dc.DrawLine(tickPen, new Point(x, y), new Point(x, y + model.TimelineRows.Count * RowHeight));
            DrawText(dc, tick.ToString("0.##", CultureInfo.InvariantCulture), x, y + model.TimelineRows.Count * RowHeight + 2, 10, muted, FontWeight.Normal);
            if (axis - tick < step) break;
        }
        for (var rowIndex = 0; rowIndex < model.TimelineRows.Count; rowIndex++)
        {
            var row = model.TimelineRows[rowIndex];
            var rowY = y + rowIndex * RowHeight;
            DrawText(dc, row.Label, 32, rowY + 8, 12, text, FontWeight.SemiBold);
            foreach (var segment in row.Segments)
            {
                var x = Left + (double)segment.Start * scale;
                var segmentWidth = (double)segment.Duration * scale;
                var fill = segment.Kind switch
                {
                    GanttSegmentKind.Execution => pidColors.GetValueOrDefault(segment.ProcessId!, palette[0]),
                    GanttSegmentKind.ContextSwitch => Color.FromRgb(0xD9, 0x77, 0x06),
                    GanttSegmentKind.IoWait => Color.FromRgb(0x3B, 0x82, 0xF6),
                    _ => dark ? Color.FromRgb(0x25, 0x2E, 0x42) : Color.FromRgb(0xE2, 0xE8, 0xF0)
                };
                dc.DrawRectangle(new SolidColorBrush(fill), null, new Rect(x, rowY + 4, Math.Max(0.2, segmentWidth), 24), 3, 3);
                var label = segment.Kind == GanttSegmentKind.ContextSwitch ? "CS" : segment.Kind == GanttSegmentKind.Idle ? "Idle" : segment.Kind == GanttSegmentKind.IoWait ? "I/O" : segment.ProcessId ?? "";
                if (segmentWidth > 32) DrawText(dc, label, x + 3, rowY + 8, 10, Colors.White, FontWeight.Bold);
            }
        }
        y += model.TimelineRows.Count * RowHeight + 25;
    }

    private static void DrawTable(DrawingContext dc, SimulationExportTable table, double width, ref double y, bool dark, Color text)
    {
        var cellWidth = (width - 64) / Math.Max(1, table.Headers.Count);
        DrawTableRow(dc, table.Headers, 32, y, cellWidth, true, dark, text);
        y += 30;
        foreach (var row in table.Rows)
        {
            DrawTableRow(dc, row, 32, y, cellWidth, false, dark, text);
            y += 30;
        }
    }

    private static void DrawTableRow(DrawingContext dc, IReadOnlyList<string> cells, double x, double y, double cellWidth, bool header, bool dark, Color text)
    {
        dc.DrawRectangle(new SolidColorBrush(dark ? (header ? Color.FromRgb(0x2A, 0x33, 0x4B) : Color.FromRgb(0x1B, 0x22, 0x34))
            : (header ? Color.FromRgb(0xE5, 0xE9, 0xF2) : Color.FromRgb(0xF8, 0xFA, 0xFD))), null,
            new Rect(x, y, cellWidth * cells.Count, 28));
        for (var index = 0; index < cells.Count; index++)
            DrawText(dc, cells[index], x + index * cellWidth + 5, y + 5, 11, text, header ? FontWeight.Bold : FontWeight.Normal);
    }

    private static void DrawText(DrawingContext dc, string value, double x, double y, double size, Color color, FontWeight weight) =>
        dc.DrawText(new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, weight), size, new SolidColorBrush(color)), new Point(x, y));
}
