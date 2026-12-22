using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using OsSim.Avalonia.Themes;
using OsSim.Avalonia.ViewModels;
using OsSim.Domain.ResourceAllocation;

namespace OsSim.Avalonia.Views;

/// <summary>
/// Live, 60fps animated 3-column Banker Resource Allocation Graph (RAG).
/// Draws curved Bezier Allocation (R→P) and Need claim (P→R) edges with marching dashes,
/// glowing data-flow orbs traveling along the exact curves, completion ripple rings,
/// resource instance dots, and real-time drag-to-rearrange nodes.
/// Strictly presentation-only; never mutates simulation state.
/// </summary>
public sealed class BankerRagLiveCanvas : Control
{
    public static readonly StyledProperty<BankerSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<BankerRagLiveCanvas, BankerSnapshot?>(nameof(Snapshot));

    public static readonly StyledProperty<bool> ShowAllocationProperty =
        AvaloniaProperty.Register<BankerRagLiveCanvas, bool>(nameof(ShowAllocation), true);

    public static readonly StyledProperty<bool> ShowNeedProperty =
        AvaloniaProperty.Register<BankerRagLiveCanvas, bool>(nameof(ShowNeed), true);

    public static readonly StyledProperty<bool> ShowLabelsProperty =
        AvaloniaProperty.Register<BankerRagLiveCanvas, bool>(nameof(ShowLabels), true);

    public static readonly StyledProperty<bool> LiveFlowEnabledProperty =
        AvaloniaProperty.Register<BankerRagLiveCanvas, bool>(nameof(LiveFlowEnabled), true);

    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, Point> _customOffsets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> _nodeHitBoxes = new(StringComparer.Ordinal);
    private double _phase;
    private double _stepPulsePhase = 1.0;
    private string? _lastCompletedId;
    private int _lastStepNumber = -1;
    private string? _draggingKey;
    private Point _dragLastPointer;

    static BankerRagLiveCanvas()
    {
        AffectsRender<BankerRagLiveCanvas>(SnapshotProperty, ShowAllocationProperty, ShowNeedProperty, ShowLabelsProperty, LiveFlowEnabledProperty);
        AffectsMeasure<BankerRagLiveCanvas>(SnapshotProperty);
    }

    public BankerRagLiveCanvas()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; // ~30 fps smooth, very low CPU
        _timer.Tick += OnTick;
        ClipToBounds = true;
    }

    public BankerSnapshot? Snapshot { get => GetValue(SnapshotProperty); set => SetValue(SnapshotProperty, value); }
    public bool ShowAllocation { get => GetValue(ShowAllocationProperty); set => SetValue(ShowAllocationProperty, value); }
    public bool ShowNeed { get => GetValue(ShowNeedProperty); set => SetValue(ShowNeedProperty, value); }
    public bool ShowLabels { get => GetValue(ShowLabelsProperty); set => SetValue(ShowLabelsProperty, value); }
    public bool LiveFlowEnabled { get => GetValue(LiveFlowEnabledProperty); set => SetValue(LiveFlowEnabledProperty, value); }

    public void ResetNodePositions()
    {
        _customOffsets.Clear();
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AppTheme.ThemeChanged += OnThemeChanged;
        if (LiveFlowEnabled) _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        AppTheme.ThemeChanged -= OnThemeChanged;
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnThemeChanged() => InvalidateVisual();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SnapshotProperty && Snapshot is { } snap)
        {
            if (snap.StepNumber == 0)
            {
                _customOffsets.Clear();
            }

            if (snap.StepNumber != _lastStepNumber)
            {
                _lastStepNumber = snap.StepNumber;
                _lastCompletedId = snap.LastCompletedProcessId;
                _stepPulsePhase = 0.0;
            }
        }
        else if (change.Property == LiveFlowEnabledProperty)
        {
            if (LiveFlowEnabled && VisualRoot is not null) _timer.Start();
            else _timer.Stop();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _phase = (_phase + 0.016) % 1.0;
        if (_stepPulsePhase < 1.0)
        {
            _stepPulsePhase = Math.Min(1.0, _stepPulsePhase + 0.025);
        }
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var snap = Snapshot;
        var count = snap is null ? 3 : Math.Max(snap.Processes.Count, (int)Math.Ceiling(snap.ResourceNames.Count / 2.0));
        var h = Math.Max(390, 68 + count * 106);
        var w = double.IsInfinity(availableSize.Width) ? 760 : Math.Max(680, availableSize.Width);
        return new Size(w, h);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetPosition(this);
        foreach (var (key, rect) in _nodeHitBoxes)
        {
            if (rect.Contains(pt))
            {
                _draggingKey = key;
                _dragLastPointer = pt;
                e.Pointer.Capture(this);
                Cursor = new Cursor(StandardCursorType.SizeAll);
                e.Handled = true;
                return;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pt = e.GetPosition(this);
        if (_draggingKey is not null)
        {
            var dx = pt.X - _dragLastPointer.X;
            var dy = pt.Y - _dragLastPointer.Y;
            _dragLastPointer = pt;
            var prev = _customOffsets.GetValueOrDefault(_draggingKey);
            _customOffsets[_draggingKey] = new Point(prev.X + dx, prev.Y + dy);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        Cursor = _nodeHitBoxes.Values.Any(r => r.Contains(pt))
            ? new Cursor(StandardCursorType.SizeAll)
            : Cursor.Default;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_draggingKey is not null)
        {
            _draggingKey = null;
            e.Pointer.Capture(null);
            Cursor = Cursor.Default;
            e.Handled = true;
        }
    }

    public override void Render(DrawingContext dc)
    {
        base.Render(dc);
        _nodeHitBoxes.Clear();

        var snap = Snapshot;
        if (snap is null) return;

        var width = Math.Max(680, Bounds.Width);
        var height = Math.Max(390, Bounds.Height);

        const double outerPad = 32;
        const double topPad = 48;
        const double bottomPad = 24;
        const double procSize = 84;
        const double resSize = 98;

        var leftResIndices = Enumerable.Range(0, snap.ResourceNames.Count).Where(i => i % 2 == 0).ToArray();
        var rightResIndices = Enumerable.Range(0, snap.ResourceNames.Count).Where(i => i % 2 != 0).ToArray();

        var leftX = outerPad;
        var rightX = width - outerPad - resSize;
        var centerX = (width - procSize) / 2;

        var dark = AppTheme.IsDark;
        var labelMuted = dark ? Color.FromRgb(0x9A, 0xA8, 0xC7) : Color.FromRgb(0x52, 0x60, 0x7A);
        var textPrimary = dark ? Color.FromRgb(0xEE, 0xF2, 0xFF) : Color.FromRgb(0x0F, 0x17, 0x2A);
        var nodeSurface = dark ? Color.FromRgb(0x1B, 0x22, 0x34) : Colors.White;
        var dotEmpty = dark ? Color.FromRgb(0x3B, 0x46, 0x66) : Color.FromRgb(0xCB, 0xD5, 0xE1);
        var indigo = dark ? Color.FromRgb(0x81, 0x8C, 0xF8) : Color.FromRgb(0x43, 0x38, 0xCA);

        // Subtle column lane backgrounds
        var laneBrush = new SolidColorBrush(dark ? Color.FromArgb(0x28, 0x3B, 0x46, 0x66) : Color.FromArgb(0x28, 0xCB, 0xD5, 0xE1));
        dc.DrawRectangle(laneBrush, null, new Rect(leftX - 10, 8, resSize + 20, height - 16), 14, 14);
        dc.DrawRectangle(laneBrush, null, new Rect(centerX - 14, 8, procSize + 28, height - 16), 14, 14);
        dc.DrawRectangle(laneBrush, null, new Rect(rightX - 10, 8, resSize + 20, height - 16), 14, 14);

        // Headers
        DrawCenteredText(dc, "RESOURCE", leftX + resSize / 2, 16, 10, labelMuted, FontWeight.Bold);
        DrawCenteredText(dc, "PROCESS", centerX + procSize / 2, 16, 10, labelMuted, FontWeight.Bold);
        DrawCenteredText(dc, "RESOURCE", rightX + resSize / 2, 16, 10, labelMuted, FontWeight.Bold);

        // Compute node rects (with drag offsets clamped safely inside canvas)
        var procRects = new Rect[snap.Processes.Count];
        for (var p = 0; p < snap.Processes.Count; p++)
        {
            var key = $"P:{snap.Processes[p].Id}";
            var off = _customOffsets.GetValueOrDefault(key);
            var y = NodeTop(p, snap.Processes.Count, procSize, topPad, bottomPad, height);
            var rect = new Rect(
                Math.Clamp(centerX + off.X, leftX + resSize + 18, rightX - procSize - 18),
                Math.Clamp(y + off.Y, topPad - 8, height - bottomPad - procSize + 8),
                procSize, procSize);
            procRects[p] = rect;
            _nodeHitBoxes[key] = rect;
        }

        var resRects = new (Rect Rect, bool IsLeft)[snap.ResourceNames.Count];
        void LayoutRes(int[] indices, double baseX, bool isLeft)
        {
            for (var i = 0; i < indices.Length; i++)
            {
                var r = indices[i];
                var key = $"R:{snap.ResourceNames[r]}";
                var off = _customOffsets.GetValueOrDefault(key);
                var y = NodeTop(i, indices.Length, resSize, topPad, bottomPad, height);
                var rect = new Rect(
                    Math.Clamp(baseX + off.X, 12, width - resSize - 12),
                    Math.Clamp(y + off.Y, topPad - 8, height - bottomPad - resSize + 8),
                    resSize, resSize);
                resRects[r] = (rect, isLeft);
                _nodeHitBoxes[key] = rect;
            }
        }
        LayoutRes(leftResIndices, leftX, true);
        LayoutRes(rightResIndices, rightX, false);

        // Draw edges + live flowing data orbs FIRST (behind nodes)
        var greenColor = dark ? Color.FromRgb(0x34, 0xD3, 0x99) : Color.FromRgb(0x05, 0x96, 0x69);
        var amberColor = dark ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xD9, 0x77, 0x06);

        for (var p = 0; p < snap.Processes.Count; p++)
        {
            var proc = snap.Processes[p];
            var isJustDone = proc.Id == _lastCompletedId;
            if (proc.IsFinished && !isJustDone) continue;

            var pr = procRects[p];
            for (var r = 0; r < snap.ResourceNames.Count; r++)
            {
                var (rr, isLeft) = resRects[r];
                var alloc = proc.Allocation[r];
                var need = proc.Need[r];
                var spread = (r - (snap.ResourceNames.Count - 1) / 2.0) * 6.5;

                var rAnchorX = isLeft ? rr.Right : rr.Left;
                var pAnchorX = isLeft ? pr.Left : pr.Right;
                var rCenterY = rr.Center.Y;
                var pCenterY = pr.Center.Y;

                if (alloc > 0 && ShowAllocation)
                {
                    var start = new Point(rAnchorX, rCenterY - 8 + spread);
                    var end = new Point(pAnchorX, pCenterY - 8 + spread);
                    DrawLiveEdge(dc, start, end, -24, greenColor, isDashed: false,
                        isHighlighted: isJustDone, isReleased: proc.IsFinished,
                        amount: alloc, label: $"A {alloc}", reverseOrb: isJustDone,
                        orbOffset: (p * 0.23 + r * 0.17) % 1.0);
                }

                if (need > 0 && ShowNeed)
                {
                    var start = new Point(pAnchorX, pCenterY + 8 + spread);
                    var end = new Point(rAnchorX, rCenterY + 8 + spread);
                    DrawLiveEdge(dc, start, end, 24, amberColor, isDashed: true,
                        isHighlighted: isJustDone, isReleased: proc.IsFinished,
                        amount: need, label: $"N {need}", reverseOrb: isJustDone,
                        orbOffset: (p * 0.31 + r * 0.13) % 1.0);
                }
            }
        }

        // Draw Process circle nodes (with animated ripple ring for just-completed process!)
        for (var p = 0; p < snap.Processes.Count; p++)
        {
            var proc = snap.Processes[p];
            var rect = procRects[p];
            var isJustDone = proc.Id == _lastCompletedId;

            if (isJustDone && LiveFlowEnabled)
            {
                var ringGrow = 18 * _stepPulsePhase;
                var ringAlpha = (byte)(Math.Clamp(1.0 - _stepPulsePhase, 0, 1) * 180);
                var ringRect = rect.Inflate(ringGrow);
                dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(ringAlpha, 0x05, 0x96, 0x69)), 3),
                    ringRect.Center, ringRect.Width / 2, ringRect.Height / 2);

                // Subtle idle breathing halo
                var breath = 4 + Math.Sin(_phase * Math.PI * 2) * 3.5;
                var haloRect = rect.Inflate(breath);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(40, 0x05, 0x96, 0x69)), null,
                    haloRect.Center, haloRect.Width / 2, haloRect.Height / 2);
            }

            var fill = proc.IsFinished
                ? new SolidColorBrush(dark
                    ? (isJustDone ? Color.FromRgb(0x13, 0x3D, 0x31) : Color.FromRgb(0x12, 0x2F, 0x28))
                    : (isJustDone ? Color.FromRgb(0xD1, 0xFA, 0xE5) : Color.FromRgb(0xE6, 0xF7, 0xF0)))
                : new SolidColorBrush(dark ? Color.FromRgb(0x25, 0x2A, 0x4A) : Color.FromRgb(0xEE, 0xF2, 0xFF));
            var stroke = proc.IsFinished
                ? new SolidColorBrush(greenColor)
                : new SolidColorBrush(indigo);

            dc.DrawEllipse(fill, new Pen(stroke, isJustDone ? 2.8 : 2.0), rect.Center, rect.Width / 2, rect.Height / 2);
            DrawCenteredText(dc, proc.Id, rect.Center.X, rect.Center.Y - 12, 15, textPrimary, FontWeight.Bold);

            var seqPos = snap.SafeSequence.ToList().IndexOf(proc.Id) + 1;
            var sub = proc.IsFinished ? (seqPos > 0 ? $"XONG · #{seqPos}" : "XONG") : "CHƯA XONG";
            var subColor = proc.IsFinished ? (dark ? Color.FromRgb(0x6E, 0xE7, 0xB7) : Color.FromRgb(0x04, 0x78, 0x57)) : labelMuted;
            DrawCenteredText(dc, sub, rect.Center.X, rect.Center.Y + 8, 9, subColor, FontWeight.Bold);
        }

        // Draw Resource square nodes with live Work/Total instance dots and exact +delta pill
        var completedProc = _lastCompletedId is null
            ? null
            : snap.Processes.FirstOrDefault(p => p.Id == _lastCompletedId);
        for (var r = 0; r < snap.ResourceNames.Count; r++)
        {
            var (rect, _) = resRects[r];
            var name = snap.ResourceNames[r];
            var work = snap.Work[r];
            var total = snap.Available[r] + snap.Processes.Sum(p => p.Allocation[r]);
            var returnedDelta = completedProc is null ? 0 : completedProc.Allocation[r];

            dc.DrawRectangle(new SolidColorBrush(nodeSurface), new Pen(new SolidColorBrush(greenColor), returnedDelta > 0 ? 2.6 : 2.0), rect, 12, 12);
            DrawCenteredText(dc, name, rect.Center.X, rect.Top + 10, 14.5, textPrimary, FontWeight.Bold);

            // Instance dots grid
            var maxShow = Math.Min(total, 20);
            const int cols = 5;
            const double dotSpacing = 12;
            var rows = (int)Math.Ceiling(maxShow / (double)cols);
            var startX = rect.Center.X - (Math.Min(maxShow, cols) - 1) * dotSpacing / 2.0;
            var startY = rect.Center.Y - (rows - 1) * dotSpacing / 2.0 + 1;

            for (var d = 0; d < maxShow; d++)
            {
                var cx = startX + (d % cols) * dotSpacing;
                var cy = startY + (d / cols) * dotSpacing;
                var isFree = d < work;
                var dotColor = isFree ? greenColor : dotEmpty;
                dc.DrawEllipse(new SolidColorBrush(dotColor), null, new Point(cx, cy), 4.0, 4.0);
            }

            DrawCenteredText(dc, $"Work {work} / {total}", rect.Center.X, rect.Bottom - 20, 9.5, dark ? Color.FromRgb(0x6E, 0xE7, 0xB7) : Color.FromRgb(0x04, 0x78, 0x57), FontWeight.Bold);

            // Floating +returned badge when last completed process returned units to this resource
            if (returnedDelta > 0)
            {
                var badgeRect = new Rect(rect.Center.X - 24, rect.Top - 12, 48, 17);
                dc.DrawRectangle(new SolidColorBrush(greenColor), new Pen(new SolidColorBrush(nodeSurface), 1.2), badgeRect, 8.5, 8.5);
                DrawCenteredText(dc, $"+{returnedDelta} trả", rect.Center.X, rect.Top - 10, 8.5, dark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White, FontWeight.Bold);
            }
        }
    }

    private void DrawLiveEdge(
        DrawingContext dc,
        Point start, Point end, double curveOffset,
        Color color, bool isDashed, bool isHighlighted, bool isReleased,
        int amount, string label, bool reverseOrb, double orbOffset)
    {
        var dx = Math.Abs(end.X - start.X) * 0.42;
        var dir = Math.Sign(end.X - start.X);
        var c1 = new Point(start.X + dir * dx, start.Y + curveOffset);
        var c2 = new Point(end.X - dir * dx, end.Y + curveOffset);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(start, isFilled: false);
            ctx.CubicBezierTo(c1, c2, end);
        }

        var opacity = isReleased ? 0.42 : isHighlighted ? 1.0 : 0.78;
        var strokeColor = Color.FromArgb((byte)(opacity * 255), color.R, color.G, color.B);
        var pen = isDashed
            ? new Pen(new SolidColorBrush(strokeColor), isHighlighted ? 2.6 : 1.7,
                new DashStyle([6, 4], LiveFlowEnabled ? -_phase * 20 : 0))
            : new Pen(new SolidColorBrush(strokeColor), isHighlighted ? 2.8 : 1.9);

        dc.DrawGeometry(null, pen, geo);

        // Arrowhead (reverses visually during active return flow)
        const double len = 9;
        const double half = 4.2;
        var angle = Math.Atan2(end.Y - c2.Y, end.X - c2.X);
        var bx = end.X - len * Math.Cos(angle);
        var by = end.Y - len * Math.Sin(angle);
        var px = half * Math.Sin(angle);
        var py = -half * Math.Cos(angle);
        var arrowGeo = new StreamGeometry();
        using (var ctx = arrowGeo.Open())
        {
            ctx.BeginFigure(end, isFilled: true);
            ctx.LineTo(new Point(bx + px, by + py));
            ctx.LineTo(new Point(bx - px, by - py));
            ctx.EndFigure(true);
        }
        dc.DrawGeometry(new SolidColorBrush(strokeColor), null, arrowGeo);

        // Live data-flow convoy carrying the EXACT unit count along the Bezier curve!
        if (LiveFlowEnabled)
        {
            // When highlighted (SAFE_STEP), emit a convoy of unit dots equal to amount (up to 6 dots)
            // PLUS a bright numbered token badge showing the exact integer count (+alloc or need).
            var dotCount = isHighlighted ? Math.Clamp(amount, 1, 6) : 1;
            var trailSpacing = 0.06;
            var headT = (_phase + orbOffset) % 1.0;

            for (var i = dotCount - 1; i >= 1; i--)
            {
                var unitT = (headT - i * trailSpacing + 1.0) % 1.0;
                if (reverseOrb) unitT = 1.0 - unitT;
                var upos = CubicBezier(start, c1, c2, end, unitT);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, color.R, color.G, color.B)),
                    new Pen(Brushes.White, 1.0), upos, 4.0, 4.0);
            }

            var tokenT = reverseOrb ? 1.0 - headT : headT;
            var pos = CubicBezier(start, c1, c2, end, tokenT);
            var tokenText = isHighlighted
                ? (isDashed ? $"≤{amount}" : $"+{amount}")
                : amount.ToString();

            var tokenW = Math.Max(20, tokenText.Length * 7.2 + 10);
            var tokenH = 18d;

            // Soft outer glow halo
            dc.DrawRectangle(
                new SolidColorBrush(Color.FromArgb(isHighlighted ? (byte)95 : (byte)55, color.R, color.G, color.B)),
                null,
                new Rect(pos.X - tokenW / 2 - 3, pos.Y - tokenH / 2 - 3, tokenW + 6, tokenH + 6),
                11, 11);

            // Crisp solid numbered token pill
            var tokenBorder = AppTheme.IsDark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White;
            var tokenTextFg = AppTheme.IsDark ? Color.FromRgb(0x0F, 0x13, 0x20) : Colors.White;
            dc.DrawRectangle(
                new SolidColorBrush(color),
                new Pen(new SolidColorBrush(tokenBorder), 1.4),
                new Rect(pos.X - tokenW / 2, pos.Y - tokenH / 2, tokenW, tokenH),
                9, 9);

            DrawCenteredText(dc, tokenText, pos.X, pos.Y - 6.5, 9.5, tokenTextFg, FontWeight.Bold);
        }

        // Static edge summary pill
        if (ShowLabels)
        {
            var pillBg = AppTheme.IsDark ? Color.FromRgb(0x1B, 0x22, 0x34) : Colors.White;
            var mid = CubicBezier(start, c1, c2, end, 0.5);
            var pillRect = new Rect(mid.X - 18, mid.Y - 8, 36, 16);
            dc.DrawRectangle(new SolidColorBrush(pillBg), new Pen(new SolidColorBrush(strokeColor), 1), pillRect, 8, 8);
            DrawCenteredText(dc, label, mid.X, mid.Y - 6, 9, strokeColor, FontWeight.Bold);
        }
    }

    private static Point CubicBezier(Point p0, Point p1, Point p2, Point p3, double t)
    {
        var inv = 1.0 - t;
        return new Point(
            inv * inv * inv * p0.X + 3 * inv * inv * t * p1.X + 3 * inv * t * t * p2.X + t * t * t * p3.X,
            inv * inv * inv * p0.Y + 3 * inv * inv * t * p1.Y + 3 * inv * t * t * p2.Y + t * t * t * p3.Y);
    }

    private static double NodeTop(int idx, int count, double nodeH, double topPad, double bottomPad, double canvasH)
    {
        if (count <= 1) return (canvasH - nodeH) / 2;
        var span = canvasH - topPad - bottomPad - nodeH;
        return topPad + idx * span / (count - 1);
    }

    private static void DrawCenteredText(DrawingContext dc, string text, double cx, double y, double size, Color color, FontWeight weight)
    {
        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, weight),
            size,
            new SolidColorBrush(color));
        dc.DrawText(ft, new Point(cx - ft.Width / 2, y));
    }
}
