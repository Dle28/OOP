using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using OsSim.Avalonia.Themes;
using OsSim.Avalonia.ViewModels;
using OsSim.Domain.Synchronization;

namespace OsSim.Avalonia.Views;

/// <summary>
/// Live animated Resource Allocation Graph (RAG) for Process Synchronization.
/// Shows circular Actors, rounded-square Resources/Semaphores with count badges,
/// solid emerald allocation arrows (R→Actor), marching dashed amber wait arrows (Actor→R),
/// flowing live orbs, crimson pulsing deadlock cycles, a circular dining table layout for
/// Dining Philosophers, and drag-to-rearrange nodes.
/// Strictly presentation-only; never mutates simulation state.
/// </summary>
public sealed class SyncRagLiveCanvas : Control
{
    public static readonly StyledProperty<SynchronizationSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<SyncRagLiveCanvas, SynchronizationSnapshot?>(nameof(Snapshot));

    public static readonly StyledProperty<bool> IsDiningLayoutProperty =
        AvaloniaProperty.Register<SyncRagLiveCanvas, bool>(nameof(IsDiningLayout), false);

    public static readonly StyledProperty<bool> LiveFlowEnabledProperty =
        AvaloniaProperty.Register<SyncRagLiveCanvas, bool>(nameof(LiveFlowEnabled), true);

    public static readonly StyledProperty<bool> ShowFullLabelsProperty =
        AvaloniaProperty.Register<SyncRagLiveCanvas, bool>(nameof(ShowFullLabels), true);

    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, Point> _customOffsets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> _nodeHitBoxes = new(StringComparer.Ordinal);
    private double _phase;
    private long _lastStepNumber = -1;
    private string? _draggingKey;
    private Point _dragLastPointer;

    static SyncRagLiveCanvas()
    {
        AffectsRender<SyncRagLiveCanvas>(SnapshotProperty, IsDiningLayoutProperty, LiveFlowEnabledProperty, ShowFullLabelsProperty);
        AffectsMeasure<SyncRagLiveCanvas>(SnapshotProperty, IsDiningLayoutProperty);
    }

    public SyncRagLiveCanvas()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += OnTick;
        ClipToBounds = true;
    }

    public SynchronizationSnapshot? Snapshot { get => GetValue(SnapshotProperty); set => SetValue(SnapshotProperty, value); }
    public bool IsDiningLayout { get => GetValue(IsDiningLayoutProperty); set => SetValue(IsDiningLayoutProperty, value); }
    public bool LiveFlowEnabled { get => GetValue(LiveFlowEnabledProperty); set => SetValue(LiveFlowEnabledProperty, value); }
    public bool ShowFullLabels { get => GetValue(ShowFullLabelsProperty); set => SetValue(ShowFullLabelsProperty, value); }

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
            if (snap.StepNumber == 0 && _lastStepNumber != 0)
            {
                _customOffsets.Clear();
            }
            _lastStepNumber = snap.StepNumber;
        }
        else if (change.Property == IsDiningLayoutProperty)
        {
            _customOffsets.Clear();
        }
        else if (change.Property == LiveFlowEnabledProperty)
        {
            if (LiveFlowEnabled && VisualRoot is not null) _timer.Start();
            else _timer.Stop();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _phase = (_phase + 0.015) % 1.0;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var w = double.IsInfinity(availableSize.Width) ? 740 : Math.Max(600, availableSize.Width);
        var h = IsDiningLayout ? 390 : 300;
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

        var width = Math.Max(600, Bounds.Width);
        var height = Math.Max(IsDiningLayout ? 360 : 280, Bounds.Height);

        var actors = snap.Actors;
        var resources = snap.Resources;
        if (actors.Count == 0 && resources.Count == 0) return;

        var cycleActors = snap.DeadlockCycles.SelectMany(c => c).ToHashSet(StringComparer.Ordinal);
        var actorCenters = new Dictionary<string, Point>(StringComparer.Ordinal);
        var actorRects = new Dictionary<string, Rect>(StringComparer.Ordinal);
        var resCenters = new Dictionary<string, Point>(StringComparer.Ordinal);
        var resRects = new Dictionary<string, Rect>(StringComparer.Ordinal);

        var dark = AppTheme.IsDark;
        var labelMuted = dark ? Color.FromRgb(0x9A, 0xA8, 0xC7) : Color.FromRgb(0x52, 0x60, 0x7A);
        var textPrimary = dark ? Color.FromRgb(0xEE, 0xF2, 0xFF) : Color.FromRgb(0x0F, 0x17, 0x2A);
        var nodeSurface = dark ? Color.FromRgb(0x1B, 0x22, 0x34) : Colors.White;
        var emerald = dark ? Color.FromRgb(0x34, 0xD3, 0x99) : Color.FromRgb(0x05, 0x96, 0x69);
        var amber = dark ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xD9, 0x77, 0x06);
        var crimson = dark ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xDC, 0x26, 0x26);
        var indigo = dark ? Color.FromRgb(0x81, 0x8C, 0xF8) : Color.FromRgb(0x43, 0x38, 0xCA);
        var slate = dark ? Color.FromRgb(0x7D, 0x8C, 0xAE) : Color.FromRgb(0x64, 0x74, 0x8B);

        const double actorRadius = 32;
        const double resW = 104;
        const double resH = 54;

        if (IsDiningLayout && actors.Count == resources.Count && actors.Count >= 3)
        {
            var cx = width / 2;
            var cy = height / 2;
            var tableRadius = Math.Min(width * 0.34, height * 0.38);

            // Subtle dining table ring in the middle
            var tableR = tableRadius * 0.56;
            dc.DrawEllipse(
                new SolidColorBrush(dark ? Color.FromArgb(0x28, 0x63, 0x66, 0xF1) : Color.FromArgb(0x28, 0xC7, 0xD2, 0xFE)),
                new Pen(new SolidColorBrush(dark ? Color.FromArgb(0x99, 0x47, 0x55, 0x69) : Color.FromArgb(0x88, 0x94, 0xA3, 0xB8)), 1.5, new DashStyle([6, 4], 0)),
                new Point(cx, cy), tableR, tableR);
            DrawCenteredText(dc, snap.IsDeadlocked ? "KẸT VÒNG!" : "BÀN ĂN", cx, cy - 7, 10.5,
                snap.IsDeadlocked ? crimson : labelMuted, FontWeight.Bold);

            var n = actors.Count;
            for (var i = 0; i < n; i++)
            {
                var actorAngle = -Math.PI / 2 + i * 2 * Math.PI / n;
                var ax = cx + Math.Cos(actorAngle) * (tableRadius + 16);
                var ay = cy + Math.Sin(actorAngle) * (tableRadius + 16);
                var aKey = $"A:{actors[i].Id}";
                var aOff = _customOffsets.GetValueOrDefault(aKey);
                var aRect = ClampRect(new Rect(ax - actorRadius + aOff.X, ay - actorRadius + aOff.Y, actorRadius * 2, actorRadius * 2), width, height);
                actorRects[actors[i].Id] = aRect;
                actorCenters[actors[i].Id] = aRect.Center;
                _nodeHitBoxes[aKey] = aRect;

                var forkAngle = actorAngle + Math.PI / n;
                var fx = cx + Math.Cos(forkAngle) * (tableRadius * 0.78);
                var fy = cy + Math.Sin(forkAngle) * (tableRadius * 0.78);
                var rKey = $"R:{resources[i].Id}";
                var rOff = _customOffsets.GetValueOrDefault(rKey);
                var forkW = 68d;
                var forkH = 40d;
                var rRect = ClampRect(new Rect(fx - forkW / 2 + rOff.X, fy - forkH / 2 + rOff.Y, forkW, forkH), width, height);
                resRects[resources[i].Id] = rRect;
                resCenters[resources[i].Id] = rRect.Center;
                _nodeHitBoxes[rKey] = rRect;
            }
        }
        else
        {
            // Clean 2-row lane backgrounds
            var laneBrush = new SolidColorBrush(dark ? Color.FromArgb(0x28, 0x3B, 0x46, 0x66) : Color.FromArgb(0x28, 0xCB, 0xD5, 0xE1));
            dc.DrawRectangle(laneBrush, null, new Rect(14, 10, width - 28, 104), 12, 12);
            dc.DrawRectangle(laneBrush, null, new Rect(14, height - 104, width - 28, 94), 12, 12);

            DrawLeftText(dc, "TIẾN TRÌNH / TÁC NHÂN (ACTOR)", 24, 16, 9.5, labelMuted, FontWeight.Bold);
            DrawLeftText(dc, "TÀI NGUYÊN / KHÓA / SEMAPHORE", 24, height - 98, 9.5, labelMuted, FontWeight.Bold);

            // Show all actors if <= 8, otherwise prioritize active/blocked ones
            var visibleActors = actors.Count <= 8
                ? actors
                : actors.Where(a => a.State == VirtualActorState.Blocked || a.HeldResources.Count > 0 || a.Id == snap.LastDispatchedActorId)
                        .Take(8)
                        .ToArray();
            if (visibleActors.Count == 0) visibleActors = actors.Take(8).ToArray();

            var aY = 38d;
            for (var i = 0; i < visibleActors.Count; i++)
            {
                var actor = visibleActors[i];
                var aKey = $"A:{actor.Id}";
                var off = _customOffsets.GetValueOrDefault(aKey);
                var x = DistributeCenter(i, visibleActors.Count, 68, width - 68);
                var rect = ClampRect(new Rect(x - actorRadius + off.X, aY + off.Y, actorRadius * 2, actorRadius * 2), width, height);
                actorRects[actor.Id] = rect;
                actorCenters[actor.Id] = rect.Center;
                _nodeHitBoxes[aKey] = rect;
            }

            var rY = height - resH - 22;
            for (var i = 0; i < resources.Count; i++)
            {
                var res = resources[i];
                var rKey = $"R:{res.Id}";
                var off = _customOffsets.GetValueOrDefault(rKey);
                var x = DistributeCenter(i, resources.Count, 84, width - 84);
                var rect = ClampRect(new Rect(x - resW / 2 + off.X, rY + off.Y, resW, resH), width, height);
                resRects[res.Id] = rect;
                resCenters[res.Id] = rect.Center;
                _nodeHitBoxes[rKey] = rect;
            }
        }

        // Draw edges behind nodes
        var pulse = 0.5 + 0.5 * Math.Sin(_phase * Math.PI * 2 * 2);

        // 1. Allocation edges: Resource -> Actor (solid emerald)
        foreach (var res in resources)
        {
            if (res.OwnerActorId is null) continue;
            if (!resRects.TryGetValue(res.Id, out var rRect) || !actorRects.TryGetValue(res.OwnerActorId, out var aRect))
                continue;

            var inCycle = cycleActors.Contains(res.OwnerActorId) && res.WaitQueue.Any(w => cycleActors.Contains(w));
            var (start, end) = ComputeBoundaryPoints(rRect.Center, aRect.Center,
                halfFrom: Math.Min(rRect.Width, rRect.Height) / 2 + 2,
                halfTo: aRect.Width / 2 + 3);
            DrawEdge(dc, start, end, -16, inCycle ? crimson : emerald, isDashed: false, isInCycle: inCycle, pulse, "GIỮ", 0.2);
        }

        // 2. Request / Wait edges: Actor -> Resource (dashed amber)
        var edgeIdx = 0;
        foreach (var edge in snap.WaitForGraph)
        {
            if (!actorRects.TryGetValue(edge.WaiterActorId, out var aRect) || !resRects.TryGetValue(edge.ResourceId, out var rRect))
                continue;

            var inCycle = cycleActors.Contains(edge.WaiterActorId) &&
                          edge.OwnerActorId is not null && cycleActors.Contains(edge.OwnerActorId);
            var (start, end) = ComputeBoundaryPoints(aRect.Center, rRect.Center,
                halfFrom: aRect.Width / 2 + 2,
                halfTo: Math.Min(rRect.Width, rRect.Height) / 2 + 3);
            DrawEdge(dc, start, end, 16, inCycle ? crimson : amber, isDashed: true, isInCycle: inCycle, pulse, "CHỜ", (edgeIdx * 0.27) % 1.0);
            edgeIdx++;
        }

        // Draw Actor circular nodes
        foreach (var actor in actors)
        {
            if (!actorRects.TryGetValue(actor.Id, out var rect)) continue;
            var inCycle = cycleActors.Contains(actor.Id);
            var isJustDispatched = actor.Id == snap.LastDispatchedActorId;
            var isBlocked = actor.State == VirtualActorState.Blocked;
            var isDone = actor.State == VirtualActorState.Terminated;

            if (inCycle && LiveFlowEnabled)
            {
                var halo = rect.Inflate(5 + pulse * 6);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(35 + pulse * 45), 0xDC, 0x26, 0x26)),
                    new Pen(new SolidColorBrush(Color.FromArgb(140, 0xDC, 0x26, 0x26)), 1.6),
                    halo.Center, halo.Width / 2, halo.Height / 2);
            }
            else if (isJustDispatched && LiveFlowEnabled)
            {
                var halo = rect.Inflate(4 + pulse * 4);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(40, 0x05, 0x96, 0x69)), null,
                    halo.Center, halo.Width / 2, halo.Height / 2);
            }

            var fill = inCycle ? (dark ? Color.FromRgb(0x3D, 0x1A, 0x26) : Color.FromRgb(0xFE, 0xE2, 0xE2))
                : isDone ? (dark ? Color.FromRgb(0x1E, 0x25, 0x38) : Color.FromRgb(0xF1, 0xF5, 0xF9))
                : isBlocked ? (dark ? Color.FromRgb(0x33, 0x25, 0x12) : Color.FromRgb(0xFF, 0xFB, 0xEB))
                : isJustDispatched ? (dark ? Color.FromRgb(0x13, 0x3D, 0x31) : Color.FromRgb(0xD1, 0xFA, 0xE5))
                : (dark ? Color.FromRgb(0x25, 0x2A, 0x4A) : Color.FromRgb(0xEE, 0xF2, 0xFF));
            var stroke = inCycle ? crimson
                : isDone ? slate
                : isBlocked ? amber
                : isJustDispatched ? emerald
                : indigo;

            dc.DrawEllipse(new SolidColorBrush(fill), new Pen(new SolidColorBrush(stroke), inCycle || isJustDispatched ? 2.6 : 1.9),
                rect.Center, rect.Width / 2, rect.Height / 2);

            var label = ShowFullLabels ? SynchronizationViewModel.ActorShortLabel(actor.Id) : ShortToken(actor.Id);
            DrawCenteredText(dc, label, rect.Center.X, rect.Center.Y - 12, 10.5, textPrimary, FontWeight.Bold);

            var sub = inCycle ? "KẸT" : isBlocked ? "CHỜ" : isDone ? "XONG" : "CHẠY";
            DrawCenteredText(dc, sub, rect.Center.X, rect.Center.Y + 4, 8.5, stroke, FontWeight.Bold);
        }

        // Draw Resource rounded-square nodes
        foreach (var res in resources)
        {
            if (!resRects.TryGetValue(res.Id, out var rect)) continue;
            var inCycle = res.OwnerActorId is not null && cycleActors.Contains(res.OwnerActorId) &&
                          res.WaitQueue.Any(w => cycleActors.Contains(w));
            var hasOwner = res.OwnerActorId is not null;
            var hasWaiters = res.WaitQueue.Count > 0;

            if (inCycle && LiveFlowEnabled)
            {
                var halo = rect.Inflate(4 + pulse * 5);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(30 + pulse * 40), 0xDC, 0x26, 0x26)), null, halo, 13, 13);
            }

            var borderColor = inCycle ? crimson : hasWaiters ? amber : hasOwner ? emerald : slate;
            dc.DrawRectangle(new SolidColorBrush(nodeSurface), new Pen(new SolidColorBrush(borderColor), inCycle ? 2.5 : 1.8), rect, 10, 10);

            var title = ShowFullLabels ? SynchronizationViewModel.ResourceShortLabel(res.Id) : res.Id;
            var titleY = IsDiningLayout ? rect.Top + 6 : rect.Top + 8;
            DrawCenteredText(dc, title, rect.Center.X, titleY, IsDiningLayout ? 9.5 : 10.5, textPrimary, FontWeight.Bold);

            // Count badge pill
            var badgeText = IsDiningLayout ? $"{res.Count}" : $"còn {res.Count}";
            var badgeW = IsDiningLayout ? 24d : 44d;
            var badgeY = rect.Bottom - 20;
            var badgeBg = res.Count > 0
                ? (dark ? Color.FromRgb(0x13, 0x33, 0x2B) : Color.FromRgb(0xD1, 0xFA, 0xE5))
                : (dark ? Color.FromRgb(0x38, 0x28, 0x11) : Color.FromRgb(0xFE, 0xF3, 0xC7));
            var badgeFg = res.Count > 0
                ? (dark ? Color.FromRgb(0x6E, 0xE7, 0xB7) : Color.FromRgb(0x06, 0x5F, 0x46))
                : (dark ? Color.FromRgb(0xFC, 0xD3, 0x4D) : Color.FromRgb(0x92, 0x40, 0x0E));
            dc.DrawRectangle(new SolidColorBrush(badgeBg), null, new Rect(rect.Center.X - badgeW / 2, badgeY, badgeW, 15), 7.5, 7.5);
            DrawCenteredText(dc, badgeText, rect.Center.X, badgeY + 1.5, 8.8, badgeFg, FontWeight.Bold);
        }
    }

    private void DrawEdge(
        DrawingContext dc, Point start, Point end, double curveOffset,
        Color color, bool isDashed, bool isInCycle, double pulse, string tag, double orbOffset)
    {
        var midX = (start.X + end.X) / 2;
        var midY = (start.Y + end.Y) / 2;
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var len = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var nx = -dy / len;
        var ny = dx / len;
        var ctrl = new Point(midX + nx * curveOffset, midY + ny * curveOffset);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(start, isFilled: false);
            ctx.QuadraticBezierTo(ctrl, end);
        }

        var thickness = isInCycle ? 2.6 + pulse * 0.8 : 2.0;
        var pen = isDashed
            ? new Pen(new SolidColorBrush(color), thickness, new DashStyle([6, 4], LiveFlowEnabled ? -_phase * 22 : 0))
            : new Pen(new SolidColorBrush(color), thickness);
        dc.DrawGeometry(null, pen, geo);

        // Arrowhead
        const double arrowLen = 9;
        const double arrowHalf = 4.2;
        var angle = Math.Atan2(end.Y - ctrl.Y, end.X - ctrl.X);
        var bx = end.X - arrowLen * Math.Cos(angle);
        var by = end.Y - arrowLen * Math.Sin(angle);
        var px = arrowHalf * Math.Sin(angle);
        var py = -arrowHalf * Math.Cos(angle);
        var arrowGeo = new StreamGeometry();
        using (var ctx = arrowGeo.Open())
        {
            ctx.BeginFigure(end, isFilled: true);
            ctx.LineTo(new Point(bx + px, by + py));
            ctx.LineTo(new Point(bx - px, by - py));
            ctx.EndFigure(true);
        }
        dc.DrawGeometry(new SolidColorBrush(color), null, arrowGeo);

        // Live flowing orb
        if (LiveFlowEnabled)
        {
            var t = (_phase + orbOffset) % 1.0;
            var pos = QuadBezier(start, ctrl, end, t);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90, color.R, color.G, color.B)), null, pos, 7.2, 7.2);
            dc.DrawEllipse(new SolidColorBrush(color), new Pen(Brushes.White, 1.2), pos, 4.2, 4.2);
        }

        // Small midpoint pill when not cluttered
        if (!IsDiningLayout)
        {
            var pillBg = AppTheme.IsDark ? Color.FromRgb(0x1B, 0x22, 0x34) : Colors.White;
            var m = QuadBezier(start, ctrl, end, 0.5);
            var pr = new Rect(m.X - 18, m.Y - 7.5, 36, 15);
            dc.DrawRectangle(new SolidColorBrush(pillBg), new Pen(new SolidColorBrush(color), 1), pr, 7.5, 7.5);
            DrawCenteredText(dc, tag, m.X, m.Y - 5.5, 8.2, color, FontWeight.Bold);
        }
    }

    private static (Point Start, Point End) ComputeBoundaryPoints(Point from, Point to, double halfFrom, double halfTo)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var dist = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var ux = dx / dist;
        var uy = dy / dist;
        return (new Point(from.X + ux * halfFrom, from.Y + uy * halfFrom),
                new Point(to.X - ux * halfTo, to.Y - uy * halfTo));
    }

    private static Point QuadBezier(Point p0, Point p1, Point p2, double t)
    {
        var inv = 1.0 - t;
        return new Point(
            inv * inv * p0.X + 2 * inv * t * p1.X + t * t * p2.X,
            inv * inv * p0.Y + 2 * inv * t * p1.Y + t * t * p2.Y);
    }

    private static double DistributeCenter(int index, int count, double minCenter, double maxCenter)
    {
        if (count <= 1) return (minCenter + maxCenter) / 2;
        return minCenter + index * (maxCenter - minCenter) / (count - 1);
    }

    private static Rect ClampRect(Rect rect, double width, double height)
    {
        var x = Math.Clamp(rect.X, 10, Math.Max(10, width - rect.Width - 10));
        var y = Math.Clamp(rect.Y, 10, Math.Max(10, height - rect.Height - 10));
        return new Rect(x, y, rect.Width, rect.Height);
    }

    private static string ShortToken(string id) => id.Length <= 6 ? id : id[..6];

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

    private static void DrawLeftText(DrawingContext dc, string text, double x, double y, double size, Color color, FontWeight weight)
    {
        var ft = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface("Inter", FontStyle.Normal, weight),
            size,
            new SolidColorBrush(color));
        dc.DrawText(ft, new Point(x, y));
    }
}
