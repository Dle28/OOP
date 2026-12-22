using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using OsSim.Wpf.ViewModels;

namespace OsSim.Wpf.Views;

/// <summary>
/// Interactive single-row CPU Gantt chart with a bottom time ruler, vertical virtual-time needle,
/// rounded PID-colored segments, and click-to-seek support.
/// </summary>
public sealed class CpuTimelineGantt : FrameworkElement
{
    public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(
        nameof(Segments), typeof(IReadOnlyList<GanttSegmentVisual>), typeof(CpuTimelineGantt),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CurrentTimeProperty = DependencyProperty.Register(
        nameof(CurrentTime), typeof(decimal), typeof(CpuTimelineGantt),
        new FrameworkPropertyMetadata(0m, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SeekCommandProperty = DependencyProperty.Register(
        nameof(SeekCommand), typeof(ICommand), typeof(CpuTimelineGantt),
        new FrameworkPropertyMetadata(null));

    private static readonly Color[] Palette =
    [
        Color.FromRgb(0x51, 0x48, 0xD8),
        Color.FromRgb(0x00, 0x6D, 0x77),
        Color.FromRgb(0x95, 0x51, 0x96),
        Color.FromRgb(0xA8, 0x5A, 0x12),
        Color.FromRgb(0x34, 0x6B, 0x48),
        Color.FromRgb(0x31, 0x5F, 0x9B)
    ];

    private readonly List<(Rect Bounds, GanttSegmentVisual Segment)> _hitTargets = [];

    public CpuTimelineGantt()
    {
        Cursor = Cursors.Hand;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeave += (_, _) => ToolTip = null;
    }

    public IReadOnlyList<GanttSegmentVisual>? Segments
    {
        get => (IReadOnlyList<GanttSegmentVisual>?)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public decimal CurrentTime
    {
        get => (decimal)GetValue(CurrentTimeProperty);
        set => SetValue(CurrentTimeProperty, value);
    }

    public ICommand? SeekCommand
    {
        get => (ICommand?)GetValue(SeekCommandProperty);
        set => SetValue(SeekCommandProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 720 : Math.Max(420, availableSize.Width);
        return new Size(width, 94);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        _hitTargets.Clear();

        var segments = Segments;
        if (segments is null || segments.Count == 0)
        {
            DrawText(dc, "Nhấn Tiến hoặc Phát để bắt đầu dựng biểu đồ Gantt.", 14, 34, Brushes.DimGray, 12, FontWeights.Normal);
            return;
        }

        const double padLeft = 16;
        const double padRight = 18;
        const double barTop = 18;
        const double barHeight = 40;
        const double rulerY = 66;

        var axisStart = segments.Min(s => s.Start);
        var axisEnd = Math.Max(axisStart + 1m, Math.Max(CurrentTime, segments.Max(s => s.End)));
        var span = (double)(axisEnd - axisStart);
        var plotWidth = Math.Max(200, ActualWidth - padLeft - padRight);
        var scale = plotWidth / span;

        // Track background
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xF0, 0xF1, 0xFB)), null,
            new Rect(padLeft, barTop, plotWidth, barHeight), 6, 6);

        // Draw each segment
        foreach (var seg in segments)
        {
            var x = padLeft + (double)(seg.Start - axisStart) * scale;
            var w = Math.Max(2, (double)(seg.End - seg.Start) * scale);
            var rect = new Rect(x, barTop, Math.Max(2, w - 1.2), barHeight);
            _hitTargets.Add((rect, seg));

            Brush fill;
            Brush fg;
            Pen? border = null;
            if (seg.IsIdle)
            {
                fill = new SolidColorBrush(Color.FromRgb(0xE8, 0xED, 0xF2));
                fg = new SolidColorBrush(Color.FromRgb(0x5D, 0x62, 0x77));
                border = new Pen(new SolidColorBrush(Color.FromRgb(0xDA, 0xDD, 0xEF)), 1);
            }
            else if (seg.IsContextSwitch)
            {
                fill = new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xE7));
                fg = new SolidColorBrush(Color.FromRgb(0xA8, 0x5A, 0x12));
                border = new Pen(new SolidColorBrush(Color.FromRgb(0xA8, 0x5A, 0x12)), 1);
            }
            else if (seg.IsIoWait)
            {
                fill = new SolidColorBrush(Color.FromRgb(0xE6, 0xEF, 0xFB));
                fg = new SolidColorBrush(Color.FromRgb(0x2F, 0x5A, 0x99));
                border = new Pen(new SolidColorBrush(Color.FromRgb(0x5C, 0x85, 0xC2)), 1);
            }
            else
            {
                var c = Palette[Math.Abs(seg.PaletteIndex) % Palette.Length];
                fill = new SolidColorBrush(c);
                fg = Brushes.White;
            }

            if (seg.IsAtCursor)
            {
                border = new Pen(new SolidColorBrush(Color.FromRgb(0x17, 0x1B, 0x2D)), 2);
            }

            dc.DrawRoundedRectangle(fill, border, rect, 5, 5);
            var ft = Format(seg.Label, fg, 11.5, FontWeights.SemiBold);
            if (ft.Width + 6 <= rect.Width)
            {
                dc.DrawText(ft, new Point(rect.X + (rect.Width - ft.Width) / 2, rect.Y + (rect.Height - ft.Height) / 2));
            }
        }

        // Bottom calibrated ruler line & ticks
        var rulerPen = new Pen(new SolidColorBrush(Color.FromRgb(0xB6, 0xBD, 0xD8)), 1);
        dc.DrawLine(rulerPen, new Point(padLeft, rulerY), new Point(padLeft + plotWidth, rulerY));

        var tickCount = Math.Max(2, Math.Min(16, (int)(plotWidth / 52)));
        var rawStep = Math.Max(1m, Math.Ceiling((axisEnd - axisStart) / tickCount));
        for (var t = axisStart; t <= axisEnd; t += rawStep)
        {
            var tx = padLeft + (double)(t - axisStart) * scale;
            dc.DrawLine(rulerPen, new Point(tx, rulerY - 3), new Point(tx, rulerY + 4));
            var txt = Format(t.ToString("0.##", CultureInfo.InvariantCulture),
                new SolidColorBrush(Color.FromRgb(0x5D, 0x62, 0x77)), 10, FontWeights.Normal);
            dc.DrawText(txt, new Point(tx - txt.Width / 2, rulerY + 6));
        }

        // Always mark exact end time if not aligned with step
        var endX = padLeft + (double)(axisEnd - axisStart) * scale;
        dc.DrawLine(rulerPen, new Point(endX, rulerY - 3), new Point(endX, rulerY + 4));

        // Vertical virtual-time needle
        var needleX = padLeft + Math.Clamp((double)(CurrentTime - axisStart) * scale, 0, plotWidth);
        var needlePen = new Pen(new SolidColorBrush(Color.FromRgb(0x40, 0x35, 0xC8)), 2);
        dc.DrawLine(needlePen, new Point(needleX, 6), new Point(needleX, rulerY + 3));
        var needleHead = new StreamGeometry();
        using (var g = needleHead.Open())
        {
            g.BeginFigure(new Point(needleX - 5, 4), true, true);
            g.LineTo(new Point(needleX + 5, 4), true, false);
            g.LineTo(new Point(needleX, 11), true, false);
        }
        dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0x40, 0x35, 0xC8)), null, needleHead);
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(this);
        foreach (var (bounds, seg) in _hitTargets)
        {
            if (bounds.Contains(pos))
            {
                if (SeekCommand?.CanExecute(seg) == true)
                {
                    SeekCommand.Execute(seg);
                }

                break;
            }
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(this);
        foreach (var (bounds, seg) in _hitTargets)
        {
            if (bounds.Contains(pos))
            {
                ToolTip = seg.Details;
                return;
            }
        }

        ToolTip = null;
    }

    private void DrawText(DrawingContext dc, string text, double x, double y, Brush brush, double size, FontWeight weight) =>
        dc.DrawText(Format(text, brush, size, weight), new Point(x, y));

    private FormattedText Format(string text, Brush brush, double size, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
