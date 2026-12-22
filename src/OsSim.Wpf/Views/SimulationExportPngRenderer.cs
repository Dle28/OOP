using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OsSim.Application;
using OsSim.Domain.Cpu;

namespace OsSim.Wpf.Views;

/// <summary>Framework-specific renderer for the shared Application export visual model.</summary>
public static class SimulationExportPngRenderer
{
    private const double Width = 1800;
    private const double Left = 220;
    private const double Right = 32;
    private const double RowHeight = 38;
    private const double MaxBitmapEdge = 12000;

    public static byte[] Render(SimulationExportData data)
    {
        var model = SimulationResultExportService.CreateVisualModel(data);
        var timelineHeight = model.TimelineRows.Count == 0 ? 0 : 65 + model.TimelineRows.Count * RowHeight;
        var tableHeight = model.Tables.Sum(table => 46 + table.Rows.Count * 30);
        var height = Math.Ceiling(120 + model.Metrics.Count * 34 + timelineHeight + tableHeight);
        var width = model.TimelineRows.Count == 0 ? Width : Math.Min(MaxBitmapEdge, Math.Max(Width, Left + Right + Math.Min((double)model.AxisEnd * 34, MaxBitmapEdge - Left - Right)));
        if (height > MaxBitmapEdge) throw new InvalidOperationException("Kết quả quá lớn để kết xuất thành một ảnh PNG an toàn.");

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            DrawText(dc, model.Title, 32, 24, 25, Brushes.DarkSlateBlue, FontWeights.Bold);
            var y = 64d;
            foreach (var metric in model.Metrics)
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xF1, 0xF4, 0xFA)), null, new Rect(32, y, width - 64, 28), 4, 4);
                DrawText(dc, $"{metric.Label}: {metric.Value}", 42, y + 5, 13, Brushes.DarkSlateGray, FontWeights.SemiBold);
                y += 34;
            }

            if (model.TimelineRows.Count > 0)
            {
                y += 4;
                DrawText(dc, "Timeline", 32, y, 16, Brushes.DarkSlateBlue, FontWeights.Bold);
                y += 28;
                DrawTimeline(dc, model, width, ref y);
            }

            foreach (var table in model.Tables)
            {
                y += 8;
                DrawText(dc, table.Title, 32, y, 16, Brushes.DarkSlateBlue, FontWeights.Bold);
                y += 26;
                DrawTable(dc, table, width, ref y);
            }
        }

        if (width < 1 || height < 1 || width > MaxBitmapEdge || height > MaxBitmapEdge)
            throw new InvalidOperationException("Kích thước PNG vượt giới hạn render an toàn.");
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    private static void DrawTimeline(DrawingContext dc, SimulationExportVisualModel model, double width, ref double y)
    {
        var axis = Math.Max(0.01m, model.AxisEnd);
        var plotWidth = width - Left - Right;
        var scale = plotWidth / (double)axis;
        var colors = new[] { Color.FromRgb(0x4F, 0x46, 0xE5), Color.FromRgb(0x0E, 0x74, 0x90), Color.FromRgb(0x93, 0x33, 0xEA), Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0x15, 0x80, 0x3D), Color.FromRgb(0x1D, 0x4E, 0xD8) };
        var ids = model.TimelineRows.SelectMany(row => row.Segments).Where(segment => segment.Kind == GanttSegmentKind.Execution).Select(segment => segment.ProcessId!).Distinct(StringComparer.Ordinal).ToArray();
        var pidColors = ids.Select((id, index) => (id, color: new SolidColorBrush(colors[index % colors.Length])))
            .ToDictionary(pair => pair.id, pair => (Brush)pair.color, StringComparer.Ordinal);
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(0xD8, 0xDE, 0xEA)), 1);
        var tickCount = Math.Clamp((int)(plotWidth / 90), 4, 28);
        var step = Math.Max(0.1m, decimal.Ceiling(axis / tickCount));
        for (var tick = 0m; tick <= axis; tick += step)
        {
            var x = Left + (double)tick * scale;
            dc.DrawLine(gridPen, new Point(x, y), new Point(x, y + model.TimelineRows.Count * RowHeight));
            DrawText(dc, tick.ToString("0.##", CultureInfo.InvariantCulture), x, y + model.TimelineRows.Count * RowHeight + 2, 10, Brushes.SlateGray, FontWeights.Normal);
            if (axis - tick < step) break;
        }
        for (var rowIndex = 0; rowIndex < model.TimelineRows.Count; rowIndex++)
        {
            var row = model.TimelineRows[rowIndex];
            var rowY = y + rowIndex * RowHeight;
            DrawText(dc, row.Label, 32, rowY + 8, 12, Brushes.Black, FontWeights.SemiBold);
            foreach (var segment in row.Segments)
            {
                var x = Left + (double)segment.Start * scale;
                var w = (double)segment.Duration * scale;
                var brush = segment.Kind switch
                {
                    GanttSegmentKind.Execution => pidColors.GetValueOrDefault(segment.ProcessId!, Brushes.SlateBlue),
                    GanttSegmentKind.ContextSwitch => Brushes.DarkOrange,
                    GanttSegmentKind.IoWait => Brushes.SteelBlue,
                    _ => Brushes.LightGray
                };
                dc.DrawRectangle(brush, null, new Rect(x, rowY + 4, Math.Max(0.2, w), 24));
                var label = segment.Kind == GanttSegmentKind.ContextSwitch ? "CS" : segment.Kind == GanttSegmentKind.Idle ? "Idle" : segment.Kind == GanttSegmentKind.IoWait ? "I/O" : segment.ProcessId ?? "";
                if (w > 32) DrawText(dc, label, x + 3, rowY + 8, 10, segment.Kind == GanttSegmentKind.Idle ? Brushes.Black : Brushes.White, FontWeights.Bold);
            }
        }
        y += model.TimelineRows.Count * RowHeight + 25;
    }

    private static void DrawTable(DrawingContext dc, SimulationExportTable table, double width, ref double y)
    {
        var columns = Math.Max(1, table.Headers.Count);
        var cellWidth = (width - 64) / columns;
        DrawTableRow(dc, table.Headers, 32, y, cellWidth, true);
        y += 30;
        foreach (var row in table.Rows)
        {
            DrawTableRow(dc, row, 32, y, cellWidth, false);
            y += 30;
        }
    }

    private static void DrawTableRow(DrawingContext dc, IReadOnlyList<string> cells, double x, double y, double cellWidth, bool header)
    {
        dc.DrawRectangle(new SolidColorBrush(header ? Color.FromRgb(0xE5, 0xE9, 0xF2) : Color.FromRgb(0xF8, 0xFA, 0xFD)), null,
            new Rect(x, y, cellWidth * cells.Count, 28));
        for (var index = 0; index < cells.Count; index++)
            DrawText(dc, cells[index], x + index * cellWidth + 5, y + 5, 11, Brushes.DarkSlateGray, header ? FontWeights.Bold : FontWeights.Normal);
    }

    private static void DrawText(DrawingContext dc, string text, double x, double y, double size, Brush brush, FontWeight weight)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, 1);
        dc.DrawText(formatted, new Point(x, y));
    }
}
