using Avalonia;
using Avalonia.Media;
using OsSim.Domain.ResourceAllocation;

namespace OsSim.Avalonia.ViewModels;

public sealed record BankerRagDot(bool IsAvailable);

public sealed record BankerRagNodeVisual(
    string NodeKey,
    string Label,
    string SubLabel,
    bool IsResource,
    bool IsFinished,
    bool IsJustCompleted,
    double Left,
    double Top,
    double Width,
    double Height,
    string BgHex,
    string BorderHex,
    string SubFgHex,
    string Details,
    IReadOnlyList<BankerRagDot> InstanceDots,
    string OverflowText);

public sealed record BankerRagEdgeVisual(
    Geometry RouteGeometry,
    Points ArrowPoints,
    bool IsAllocation,
    bool IsHighlighted,
    bool IsReleased,
    string Label,
    double LabelX,
    double LabelY,
    string StrokeHex,
    double Opacity,
    string Details);

public sealed record BankerRagGraphVisual(
    double CanvasWidth,
    double CanvasHeight,
    double LeftHeaderLeft,
    double CenterHeaderLeft,
    double RightHeaderLeft,
    IReadOnlyList<BankerRagNodeVisual> Nodes,
    IReadOnlyList<BankerRagEdgeVisual> Edges,
    string SummaryText);

/// <summary>
/// Projects a <see cref="BankerSnapshot"/> into a classic 3-column interactive RAG canvas:
/// Resources split left/right with visual instance dots; circular Processes in the center.
/// </summary>
public static class BankerRagProjector
{
    private const double MinCanvasWidth = 760;
    private const double MinCanvasHeight = 360;
    private const double OuterPad = 24;
    private const double TopPad = 48;
    private const double BottomPad = 28;
    private const double HeaderWidth = 96;
    private const double ProcessSize = 86;
    private const double ResourceSize = 98;
    private const int MaxDots = 24;

    public static BankerRagGraphVisual Project(
        BankerSnapshot? snapshot,
        bool showAllocation = true,
        bool showNeed = true)
    {
        if (snapshot is null)
        {
            return new BankerRagGraphVisual(
                MinCanvasWidth, MinCanvasHeight,
                OuterPad, (MinCanvasWidth - HeaderWidth) / 2, MinCanvasWidth - OuterPad - HeaderWidth,
                [], [], "Chưa có snapshot Banker.");
        }

        var procCount = snapshot.Processes.Count;
        var resCount = snapshot.ResourceNames.Count;
        var leftResIndices = Enumerable.Range(0, resCount).Where(i => i % 2 == 0).ToArray();
        var rightResIndices = Enumerable.Range(0, resCount).Where(i => i % 2 != 0).ToArray();

        var maxSideCount = Math.Max(procCount, Math.Max(leftResIndices.Length, rightResIndices.Length));
        var canvasHeight = Math.Max(MinCanvasHeight, TopPad + BottomPad + maxSideCount * 110);
        var canvasWidth = MinCanvasWidth;

        var leftResX = OuterPad;
        var rightResX = canvasWidth - OuterPad - ResourceSize;
        var centerProcX = (canvasWidth - ProcessSize) / 2;

        var nodes = new List<BankerRagNodeVisual>();
        var procCenters = new Dictionary<int, (double Left, double Top)>();
        var resCenters = new Dictionary<int, (double Left, double Top, bool IsLeft)>();

        // Center column: Process circles
        for (var p = 0; p < procCount; p++)
        {
            var proc = snapshot.Processes[p];
            var top = NodeTop(p, procCount, ProcessSize, canvasHeight);
            procCenters[p] = (centerProcX, top);

            var seqPos = snapshot.SafeSequence.ToList().IndexOf(proc.Id) + 1;
            var justDone = proc.Id == snapshot.LastCompletedProcessId;
            var (bg, border, subFg, sub) = proc.IsFinished
                ? (justDone ? "#D1FAE5" : "#E6F7F0", "#059669", "#047857", seqPos > 0 ? $"XONG · #{seqPos}" : "XONG")
                : ("#EEF2FF", "#4338CA", "#5F6B85", "CHƯA XONG");

            var allocText = FormatVec(snapshot.ResourceNames, proc.Allocation);
            var needText = FormatVec(snapshot.ResourceNames, proc.Need);
            nodes.Add(new BankerRagNodeVisual(
                $"P:{proc.Id}", proc.Id, sub,
                IsResource: false, proc.IsFinished, justDone,
                centerProcX, top, ProcessSize, ProcessSize,
                bg, border, subFg,
                $"{proc.Id} · {(proc.IsFinished ? "Hoàn tất" : "Chưa xong")}\nAllocation: {allocText}\nNeed: {needText}",
                [], string.Empty));
        }

        // Outer left & right columns: Resource squares with instance dots
        void AddResourceColumn(int[] indices, double x, bool isLeft)
        {
            for (var pos = 0; pos < indices.Length; pos++)
            {
                var r = indices[pos];
                var top = NodeTop(pos, indices.Length, ResourceSize, canvasHeight);
                resCenters[r] = (x, top, isLeft);

                var name = snapshot.ResourceNames[r];
                var work = snapshot.Work[r];
                var total = snapshot.Available[r] + snapshot.Processes.Sum(p => p.Allocation[r]);
                var shown = Math.Min(total, MaxDots);
                var dots = Enumerable.Range(0, shown)
                    .Select(i => new BankerRagDot(i < work))
                    .ToArray();
                var overflow = total > MaxDots ? $"+{total - MaxDots}" : string.Empty;

                nodes.Add(new BankerRagNodeVisual(
                    $"R:{name}", name, $"Work {work} / {total}",
                    IsResource: true, IsFinished: false, IsJustCompleted: false,
                    x, top, ResourceSize, ResourceSize,
                    "#FFFFFF", "#059669", "#047857",
                    $"Tài nguyên {name}\nĐang khả dụng (Work): {work} / Tổng: {total}\nChấm xanh = còn trống · chấm xám = đang cấp phát",
                    dots, overflow));
            }
        }

        AddResourceColumn(leftResIndices, leftResX, isLeft: true);
        AddResourceColumn(rightResIndices, rightResX, isLeft: false);

        // Edges: curved Bezier Allocation (R -> P) and Need claim (P -> R)
        var edges = new List<BankerRagEdgeVisual>();
        for (var p = 0; p < procCount; p++)
        {
            var proc = snapshot.Processes[p];
            var isLastCompleted = proc.Id == snapshot.LastCompletedProcessId;
            if (proc.IsFinished && !isLastCompleted) continue;

            var (px, py) = procCenters[p];
            for (var r = 0; r < resCount; r++)
            {
                var (rx, ry, isLeft) = resCenters[r];
                var alloc = proc.Allocation[r];
                var need = proc.Need[r];

                var rEdgeX = isLeft ? rx + ResourceSize : rx;
                var pEdgeX = isLeft ? px : px + ProcessSize;
                var pBaseY = py + ProcessSize / 2;
                var rBaseY = ry + ResourceSize / 2;
                var spread = (r - (resCount - 1) / 2.0) * 6;

                if (alloc > 0 && showAllocation)
                {
                    edges.Add(BuildEdge(
                        new Point(rEdgeX, rBaseY - 7 + spread),
                        new Point(pEdgeX, pBaseY - 7 + spread),
                        curveY: -22,
                        isAllocation: true,
                        isHighlighted: isLastCompleted,
                        isReleased: proc.IsFinished,
                        label: $"A {alloc}",
                        strokeHex: "#059669",
                        details: $"{snapshot.ResourceNames[r]} → {proc.Id} · Allocation: {alloc}"));
                }

                if (need > 0 && showNeed)
                {
                    edges.Add(BuildEdge(
                        new Point(pEdgeX, pBaseY + 7 + spread),
                        new Point(rEdgeX, rBaseY + 7 + spread),
                        curveY: 22,
                        isAllocation: false,
                        isHighlighted: isLastCompleted,
                        isReleased: proc.IsFinished,
                        label: $"N {need}",
                        strokeHex: "#D97706",
                        details: $"{proc.Id} → {snapshot.ResourceNames[r]} · Need claim: {need}"));
                }
            }
        }

        var summary = snapshot.State switch
        {
            BankerRunState.Safe => $"Trạng thái AN TOÀN · Chuỗi: {string.Join(" → ", snapshot.SafeSequence)}",
            BankerRunState.Unsafe => "CẢNH BÁO UNSAFE · Không tìm được tiến trình thỏa mãn Need ≤ Work!",
            _ => snapshot.LastCompletedProcessId is { } done
                ? $"Bước {snapshot.StepNumber}: {done} thỏa Need ≤ Work và đã hoàn trả Allocation về Work."
                : "Ban đầu: Nét liền xanh (R → P) là Allocation · Nét đứt cam (P → R) là Need claim."
        };

        return new BankerRagGraphVisual(
            canvasWidth, canvasHeight,
            leftResX + (ResourceSize - HeaderWidth) / 2,
            centerProcX + (ProcessSize - HeaderWidth) / 2,
            rightResX + (ResourceSize - HeaderWidth) / 2,
            nodes, edges, summary);
    }

    private static BankerRagEdgeVisual BuildEdge(
        Point start, Point end, double curveY,
        bool isAllocation, bool isHighlighted, bool isReleased,
        string label, string strokeHex, string details)
    {
        var dx = Math.Abs(end.X - start.X) * 0.42;
        var dir = Math.Sign(end.X - start.X);
        var c1 = new Point(start.X + dir * dx, start.Y + curveY);
        var c2 = new Point(end.X - dir * dx, end.Y + curveY);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(start, isFilled: false);
            ctx.CubicBezierTo(c1, c2, end);
        }

        const double len = 9;
        const double half = 4.2;
        var angle = Math.Atan2(end.Y - c2.Y, end.X - c2.X);
        var bx = end.X - len * Math.Cos(angle);
        var by = end.Y - len * Math.Sin(angle);
        var px = half * Math.Sin(angle);
        var py = -half * Math.Cos(angle);
        var arrow = new Points
        {
            end,
            new(bx + px, by + py),
            new(bx - px, by - py)
        };

        // Place badge near the curve midpoint
        var midX = 0.125 * start.X + 0.375 * c1.X + 0.375 * c2.X + 0.125 * end.X - 18;
        var midY = 0.125 * start.Y + 0.375 * c1.Y + 0.375 * c2.Y + 0.125 * end.Y - 9;

        return new BankerRagEdgeVisual(
            geo, arrow, isAllocation, isHighlighted, isReleased,
            label, midX, midY, strokeHex,
            isReleased ? 0.38 : isHighlighted ? 1.0 : 0.82,
            details);
    }

    private static double NodeTop(int index, int count, double height, double canvasHeight)
    {
        if (count <= 1) return (canvasHeight - height) / 2;
        var avail = canvasHeight - TopPad - BottomPad - height;
        return TopPad + index * avail / (count - 1);
    }

    private static string FormatVec(IReadOnlyList<string> names, IReadOnlyList<int> vals) =>
        string.Join(", ", vals.Select((v, i) => $"{names[i]}:{v}"));
}
