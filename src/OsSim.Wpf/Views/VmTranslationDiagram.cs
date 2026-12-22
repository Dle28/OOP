using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OsSim.Domain.Memory;

namespace OsSim.Wpf.Views;

/// <summary>
/// Renders a branching address-translation diagram showing:
/// - Green shortcut path for TLB Hit directly to PFN/Physical Address
/// - Amber path for TLB Miss -> Page Table Hit -> PFN
/// - Red path for Page Fault -> Swap/Replace -> Frame RAM -> Physical Address
/// </summary>
public sealed class VmTranslationDiagram : FrameworkElement
{
    public static readonly DependencyProperty OutcomeProperty = DependencyProperty.Register(
        nameof(Outcome), typeof(MemoryAccessOutcome?), typeof(VmTranslationDiagram),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VirtualAddressTextProperty = DependencyProperty.Register(
        nameof(VirtualAddressText), typeof(string), typeof(VmTranslationDiagram),
        new FrameworkPropertyMetadata("—", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VpnOffsetTextProperty = DependencyProperty.Register(
        nameof(VpnOffsetText), typeof(string), typeof(VmTranslationDiagram),
        new FrameworkPropertyMetadata("VPN / Offset", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PhysicalAddressTextProperty = DependencyProperty.Register(
        nameof(PhysicalAddressText), typeof(string), typeof(VmTranslationDiagram),
        new FrameworkPropertyMetadata("—", FrameworkPropertyMetadataOptions.AffectsRender));

    public MemoryAccessOutcome? Outcome
    {
        get => (MemoryAccessOutcome?)GetValue(OutcomeProperty);
        set => SetValue(OutcomeProperty, value);
    }

    public string VirtualAddressText
    {
        get => (string)GetValue(VirtualAddressTextProperty);
        set => SetValue(VirtualAddressTextProperty, value);
    }

    public string VpnOffsetText
    {
        get => (string)GetValue(VpnOffsetTextProperty);
        set => SetValue(VpnOffsetTextProperty, value);
    }

    public string PhysicalAddressText
    {
        get => (string)GetValue(PhysicalAddressTextProperty);
        set => SetValue(PhysicalAddressTextProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var w = double.IsInfinity(availableSize.Width) ? 740 : Math.Max(540, availableSize.Width);
        return new Size(w, 128);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var w = Math.Max(540, ActualWidth);
        var boxW = Math.Clamp((w - 150) / 5, 92, 138);
        var gap = Math.Max(18, (w - 24 - boxW * 5) / 4);

        double x0 = 12;
        double x1 = x0 + boxW + gap;
        double x2 = x1 + boxW + gap;
        double x3 = x2 + boxW + gap;
        double x4 = x3 + boxW + gap;

        var topY = 44d;
        var boxH = 52d;

        var tlbHit = Outcome == MemoryAccessOutcome.TlbHit;
        var ptHit = Outcome == MemoryAccessOutcome.PageTableHit;
        var fault = Outcome == MemoryAccessOutcome.PageFault;
        var hasOutcome = Outcome is not null;

        var green = Color.FromRgb(0x08, 0x7A, 0x55);
        var greenSoft = Color.FromRgb(0xE8, 0xF5, 0xEF);
        var amber = Color.FromRgb(0xA8, 0x5A, 0x12);
        var amberSoft = Color.FromRgb(0xFF, 0xF3, 0xE7);
        var red = Color.FromRgb(0xB4, 0x3B, 0x45);
        var redSoft = Color.FromRgb(0xFC, 0xEE, 0xEF);
        var indigo = Color.FromRgb(0x40, 0x35, 0xC8);
        var indigoSoft = Color.FromRgb(0xEF, 0xEE, 0xFF);
        var muted = Color.FromRgb(0xC6, 0xCA, 0xDC);
        var mutedSoft = Color.FromRgb(0xF5, 0xF6, 0xFC);

        // Straight base connectors
        DrawArrow(dc, new Point(x0 + boxW, topY + boxH / 2), new Point(x1, topY + boxH / 2),
            hasOutcome ? indigo : muted, hasOutcome ? 2.2 : 1.3, null);

        // Top green shortcut arrow: TLB Hit -> Physical Address (bypasses Page Table & Fault)
        var bypass = new PathGeometry();
        var bypassStart = new Point(x1 + boxW / 2, topY);
        var bypassEnd = new Point(x4 + boxW / 2, topY);
        var bypassFig = new PathFigure { StartPoint = bypassStart, IsClosed = false };
        bypassFig.Segments.Add(new BezierSegment(
            new Point(x1 + boxW / 2, 10),
            new Point(x4 + boxW / 2, 10),
            bypassEnd, true));
        bypass.Figures.Add(bypassFig);
        var bypassColor = tlbHit ? green : muted;
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(bypassColor), tlbHit ? 2.6 : 1.2)
        { DashStyle = tlbHit ? DashStyles.Solid : new DashStyle([4, 3], 0) }, bypass);
        DrawArrowHead(dc, bypassEnd, new Point(x4 + boxW / 2, 18), bypassColor);
        var hitBadge = Format("TLB HIT → đi tắt sang PFN", new SolidColorBrush(tlbHit ? green : Color.FromRgb(0x78, 0x7E, 0x96)),
            10, tlbHit ? FontWeights.Bold : FontWeights.Normal);
        dc.DrawText(hitBadge, new Point((x1 + x4 + boxW) / 2 - hitBadge.Width / 2, 2));

        // TLB Miss -> Page Table
        var missActive = ptHit || fault;
        DrawArrow(dc, new Point(x1 + boxW, topY + boxH / 2), new Point(x2, topY + boxH / 2),
            missActive ? amber : muted, missActive ? 2.2 : 1.2, "Miss");

        // Bottom amber shortcut: Page Table Hit -> Physical Address (bypasses Fault/Swap)
        var ptBypass = new PathGeometry();
        var ptStart = new Point(x2 + boxW / 2, topY + boxH);
        var ptEnd = new Point(x4 + boxW / 2, topY + boxH);
        var ptFig = new PathFigure { StartPoint = ptStart, IsClosed = false };
        ptFig.Segments.Add(new BezierSegment(
            new Point(x2 + boxW / 2, 120),
            new Point(x4 + boxW / 2, 120),
            ptEnd, true));
        ptBypass.Figures.Add(ptFig);
        var ptColor = ptHit ? green : muted;
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(ptColor), ptHit ? 2.5 : 1.2)
        { DashStyle = ptHit ? DashStyles.Solid : new DashStyle([4, 3], 0) }, ptBypass);
        DrawArrowHead(dc, ptEnd, new Point(x4 + boxW / 2, 112), ptColor);
        var ptBadge = Format("PT HIT → bỏ qua Swap", new SolidColorBrush(ptHit ? green : Color.FromRgb(0x78, 0x7E, 0x96)),
            10, ptHit ? FontWeights.Bold : FontWeights.Normal);
        dc.DrawText(ptBadge, new Point((x2 + x4 + boxW) / 2 - ptBadge.Width / 2, 112));

        // Page Table -> Page Fault -> Physical Address
        DrawArrow(dc, new Point(x2 + boxW, topY + boxH / 2), new Point(x3, topY + boxH / 2),
            fault ? red : muted, fault ? 2.4 : 1.2, fault ? "Fault" : null);
        DrawArrow(dc, new Point(x3 + boxW, topY + boxH / 2), new Point(x4, topY + boxH / 2),
            fault ? red : muted, fault ? 2.4 : 1.2, null);

        // Draw 5 crisp boxes
        DrawBox(dc, new Rect(x0, topY, boxW, boxH), "ĐỊA CHỈ ẢO",
            hasOutcome ? VpnOffsetText : "Chờ truy cập",
            hasOutcome ? indigoSoft : mutedSoft, hasOutcome ? indigo : muted);

        DrawBox(dc, new Rect(x1, topY, boxW, boxH), "TRA TLB",
            tlbHit ? "HIT ✓" : missActive ? "MISS" : "Cache nhanh",
            tlbHit ? greenSoft : missActive ? amberSoft : mutedSoft,
            tlbHit ? green : missActive ? amber : muted);

        DrawBox(dc, new Rect(x2, topY, boxW, boxH), "BẢNG TRANG",
            ptHit ? "HIT ✓" : fault ? "MISS" : tlbHit ? "Bỏ qua" : "RAM mapping",
            ptHit ? greenSoft : fault ? redSoft : mutedSoft,
            ptHit ? green : fault ? red : muted);

        DrawBox(dc, new Rect(x3, topY, boxW, boxH), "LỖI TRANG",
            fault ? "Nạp / Thay" : hasOutcome ? "Bỏ qua" : "Swap disk",
            fault ? redSoft : mutedSoft,
            fault ? red : muted);

        DrawBox(dc, new Rect(x4, topY, boxW, boxH), "ĐỊA CHỈ VẬT LÝ",
            hasOutcome ? PhysicalAddressText : "PFN + Offset",
            hasOutcome ? (fault ? amberSoft : greenSoft) : mutedSoft,
            hasOutcome ? (fault ? amber : green) : muted);
    }

    private void DrawBox(DrawingContext dc, Rect rect, string title, string subtitle, Color bg, Color border)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(border), 1.6), rect, 8, 8);
        var t = Format(title, new SolidColorBrush(Color.FromRgb(0x5D, 0x62, 0x77)), 9.2, FontWeights.Bold);
        var s = Format(subtitle, new SolidColorBrush(Color.FromRgb(0x17, 0x1B, 0x2D)), 11.5, FontWeights.SemiBold);
        dc.DrawText(t, new Point(rect.X + (rect.Width - t.Width) / 2, rect.Y + 9));
        dc.DrawText(s, new Point(rect.X + (rect.Width - s.Width) / 2, rect.Y + 25));
    }

    private void DrawArrow(DrawingContext dc, Point start, Point end, Color color, double thickness, string? label)
    {
        dc.DrawLine(new Pen(new SolidColorBrush(color), thickness), start, end);
        DrawArrowHead(dc, end, start, color);
        if (!string.IsNullOrEmpty(label))
        {
            var ft = Format(label, new SolidColorBrush(color), 9.5, FontWeights.Bold);
            dc.DrawText(ft, new Point((start.X + end.X - ft.Width) / 2, start.Y - 15));
        }
    }

    private static void DrawArrowHead(DrawingContext dc, Point tip, Point from, Color color)
    {
        const double len = 7.5;
        const double half = 3.6;
        var angle = Math.Atan2(tip.Y - from.Y, tip.X - from.X);
        var bx = tip.X - len * Math.Cos(angle);
        var by = tip.Y - len * Math.Sin(angle);
        var px = half * Math.Sin(angle);
        var py = -half * Math.Cos(angle);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(tip, true, true);
            ctx.LineTo(new Point(bx + px, by + py), true, false);
            ctx.LineTo(new Point(bx - px, by - py), true, false);
        }
        dc.DrawGeometry(new SolidColorBrush(color), null, geo);
    }

    private FormattedText Format(string text, Brush brush, double size, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
