using System.Windows;
using System.Windows.Media;
using OsSim.Domain.Synchronization;

namespace OsSim.Wpf.ViewModels;

public sealed record SyncRagNodeVisual(
    string NodeKey,
    string Label,
    string SubLabel,
    bool IsResource,
    bool IsInCycle,
    double Left,
    double Top,
    double Width,
    double Height,
    string ToolTipText);

public sealed record SyncRagEdgeVisual(
    PathGeometry RouteGeometry,
    PointCollection ArrowPoints,
    bool IsAllocation,
    bool IsInCycle,
    string ToolTipText);

public sealed record SyncRagGraphVisual(
    double CanvasWidth,
    double CanvasHeight,
    IReadOnlyList<SyncRagNodeVisual> Nodes,
    IReadOnlyList<SyncRagEdgeVisual> Edges,
    bool HasDeadlockCycle,
    string CycleBannerText);

/// <summary>
/// Projects a <see cref="SynchronizationSnapshot"/> into a classic node-edge RAG canvas
/// with directional curved arrows and deadlock cycle highlighting.
/// </summary>
public static class SynchronizationRagProjector
{
    public static SyncRagGraphVisual Project(
        SynchronizationSnapshot? snapshot,
        Func<string, string> actorLabel,
        Func<string, string> resourceLabel)
    {
        const double width = 720;
        const double height = 270;
        if (snapshot is null)
        {
            return new SyncRagGraphVisual(width, height, [], [], false, string.Empty);
        }

        // Collect actors & resources that participate in WaitForGraph or hold resources, or show all if small.
        var activeActors = snapshot.Actors
            .Where(a => a.State == VirtualActorState.Blocked || a.HeldResources.Count > 0 || snapshot.Actors.Count <= 6)
            .ToArray();
        var activeResources = snapshot.Resources
            .Where(r => r.OwnerActorId is not null || r.WaitQueue.Count > 0 || snapshot.Resources.Count <= 5)
            .ToArray();

        if (activeActors.Length == 0 || activeResources.Length == 0)
        {
            return new SyncRagGraphVisual(width, height, [], [], false, string.Empty);
        }

        var cycleActors = snapshot.DeadlockCycles
            .SelectMany(c => c)
            .ToHashSet(StringComparer.Ordinal);

        const double nodeW = 104;
        const double actorH = 44;
        const double resH = 42;
        var dynamicWidth = Math.Max(width, Math.Max(activeActors.Length, activeResources.Length) * 124 + 40);
        const double actorY = 26;
        const double resY = 186;

        var nodes = new List<SyncRagNodeVisual>();
        var actorCenters = new Dictionary<string, Point>(StringComparer.Ordinal);
        var resCenters = new Dictionary<string, Point>(StringComparer.Ordinal);

        for (var i = 0; i < activeActors.Length; i++)
        {
            var actor = activeActors[i];
            var x = DistributeX(i, activeActors.Length, dynamicWidth, nodeW);
            var inCycle = cycleActors.Contains(actor.Id);
            nodes.Add(new SyncRagNodeVisual(
                $"A:{actor.Id}",
                ShortLabel(actorLabel(actor.Id)),
                actor.State == VirtualActorState.Blocked ? "Đang chờ" : actor.State == VirtualActorState.Ready ? "Sẵn sàng" : "Xong",
                IsResource: false,
                IsInCycle: inCycle,
                x, actorY, nodeW, actorH,
                $"{actorLabel(actor.Id)} ({actor.State})"));
            actorCenters[actor.Id] = new Point(x + nodeW / 2, actorY + actorH);
        }

        for (var i = 0; i < activeResources.Length; i++)
        {
            var res = activeResources[i];
            var x = DistributeX(i, activeResources.Length, dynamicWidth, nodeW);
            var inCycle = (res.OwnerActorId is not null && cycleActors.Contains(res.OwnerActorId)) &&
                          res.WaitQueue.Any(w => cycleActors.Contains(w));
            nodes.Add(new SyncRagNodeVisual(
                $"R:{res.Id}",
                ShortLabel(resourceLabel(res.Id)),
                $"Count: {res.Count}",
                IsResource: true,
                IsInCycle: inCycle,
                x, resY, nodeW, resH,
                $"{resourceLabel(res.Id)} · count={res.Count}" + (res.OwnerActorId is null ? "" : $" · giữ bởi {actorLabel(res.OwnerActorId)}")));
            resCenters[res.Id] = new Point(x + nodeW / 2, resY);
        }

        var edges = new List<SyncRagEdgeVisual>();
        // Allocation edges: Resource -> Actor
        foreach (var res in activeResources)
        {
            if (res.OwnerActorId is not null && actorCenters.TryGetValue(res.OwnerActorId, out var target) &&
                resCenters.TryGetValue(res.Id, out var source))
            {
                var inCycle = cycleActors.Contains(res.OwnerActorId) && res.WaitQueue.Any(w => cycleActors.Contains(w));
                edges.Add(BuildEdge(source, target, -18, isAllocation: true, inCycle,
                    $"{resourceLabel(res.Id)} đang cấp cho {actorLabel(res.OwnerActorId)}"));
            }
        }

        // Request edges: Actor -> Resource
        foreach (var edge in snapshot.WaitForGraph)
        {
            if (actorCenters.TryGetValue(edge.WaiterActorId, out var source) &&
                resCenters.TryGetValue(edge.ResourceId, out var target))
            {
                var inCycle = cycleActors.Contains(edge.WaiterActorId) &&
                              edge.OwnerActorId is not null && cycleActors.Contains(edge.OwnerActorId);
                edges.Add(BuildEdge(source, target, 18, isAllocation: false, inCycle,
                    $"{actorLabel(edge.WaiterActorId)} đang chờ {resourceLabel(edge.ResourceId)}"));
            }
        }

        var banner = snapshot.DeadlockCycles.Count > 0
            ? "DEADLOCK: " + string.Join("  |  ", snapshot.DeadlockCycles.Select(c =>
                string.Join(" → ", c.Append(c[0]).Select(actorLabel))))
            : string.Empty;

        return new SyncRagGraphVisual(dynamicWidth, height, nodes, edges, snapshot.DeadlockCycles.Count > 0, banner);
    }

    private static double DistributeX(int index, int count, double canvasWidth, double nodeWidth)
    {
        if (count == 1) return (canvasWidth - nodeWidth) / 2;
        const double pad = 28;
        var span = canvasWidth - pad * 2 - nodeWidth;
        return pad + span * index / (count - 1);
    }

    private static SyncRagEdgeVisual BuildEdge(
        Point start,
        Point end,
        double curveOffset,
        bool isAllocation,
        bool isInCycle,
        string tooltip)
    {
        var midX = (start.X + end.X) / 2 + curveOffset;
        var midY = (start.Y + end.Y) / 2;
        var control = new Point(midX, midY);

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new QuadraticBezierSegment(control, end, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);

        const double arrowLen = 9;
        const double arrowHalf = 4;
        var angle = Math.Atan2(end.Y - control.Y, end.X - control.X);
        var bx = end.X - arrowLen * Math.Cos(angle);
        var by = end.Y - arrowLen * Math.Sin(angle);
        var px = arrowHalf * Math.Sin(angle);
        var py = -arrowHalf * Math.Cos(angle);
        var arrow = new PointCollection
        {
            end,
            new(bx + px, by + py),
            new(bx - px, by - py)
        };

        return new SyncRagEdgeVisual(geometry, arrow, isAllocation, isInCycle, tooltip);
    }

    private static string ShortLabel(string text) => text.Length <= 15 ? text : text[..14] + "…";
}
