using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using OsSim.Domain.ResourceAllocation;

namespace OsSim.Wpf.ViewModels;

/// <summary>
/// Projects a Banker snapshot into a view-only RAG. Node order is optimized from the
/// scenario's fixed relationships so playback does not move nodes between steps.
/// </summary>
public static class BankerRagProjector
{
    private const double MinimumCanvasWidth = 760;
    private const double OuterPadding = 16;
    private const double MinimumColumnGap = 70;
    private const double HeaderWidth = 88;
    private const double TopPadding = 48;
    private const double BottomPadding = 32;
    private const double MinimumCanvasHeight = 340;
    private const double LayoutRowSpacing = 84;
    private const double MinimumNodeSize = 88;
    private const double NodeVerticalGap = 18;
    private const double PortInset = 10;
    private const double PortSpacing = 9;
    private const double ParallelPortOffset = 2.5;
    private const double AllocationLaneOffset = -24;
    private const double NeedLaneOffset = 24;
    private const double NeedFlowDurationMilliseconds = 420;
    private const double CompletionPulseDurationMilliseconds = 300;
    private const double AllocationFlowDurationMilliseconds = 420;
    private const int MaximumResourceDots = 24;
    private const int ResourceDotColumns = 8;
    private const int BarycenterSweeps = 8;

    public static BankerRagGraphVisual Project(
        BankerSnapshot? snapshot,
        bool showAllocationEdges = true,
        bool showNeedEdges = true,
        IReadOnlyDictionary<string, Point>? nodePositions = null)
    {
        if (snapshot is null)
        {
            return new BankerRagGraphVisual(
                MinimumCanvasWidth,
                MinimumCanvasHeight,
                "Đồ thị sẽ xuất hiện khi có snapshot Banker.",
                OuterPadding,
                (MinimumCanvasWidth - HeaderWidth) / 2,
                MinimumCanvasWidth - OuterPadding - HeaderWidth,
                Array.Empty<BankerRagNodeVisual>(),
                Array.Empty<BankerGraphEdgeVisual>());
        }

        var processHeight = GetProcessNodeHeight(snapshot);
        var resourceSize = GetResourceNodeSize(snapshot);
        var layout = OptimizeNodeOrder(snapshot, processHeight, resourceSize);
        var contentHeight = GetCanvasHeight(snapshot, layout, processHeight, resourceSize);
        var edgeSummary = (showAllocationEdges, showNeedEdges) switch
        {
            (true, true) => "Đang xem Allocation và Need.",
            (true, false) => "Đang xem Allocation; bật Need để đối chiếu yêu cầu tối đa.",
            (false, true) => "Đang xem Need; bật Allocation để đối chiếu tài nguyên đã cấp.",
            _ => "Hãy bật Allocation hoặc Need để xem cạnh trên đồ thị."
        };
        var canvasHeight = Math.Max(
            MinimumCanvasHeight,
            contentHeight);
        var animationSummary = GetAnimationSummary(snapshot, showNeedEdges);

        var nodes = BuildNodes(snapshot, layout, canvasHeight, processHeight, resourceSize,
            showNeedEdges, nodePositions);
        var graph = new BankerRagGraphVisual(
            layout.CanvasWidth,
            canvasHeight,
            $"Ba dải: tài nguyên chia đều hai bên, tiến trình ở giữa. Kéo nút trong dải để sắp xếp; các cạnh bám theo. Nét liền là Allocation; nét đứt là Need claim. {edgeSummary} {animationSummary}",
            layout.LeftResourceLeft + (resourceSize - HeaderWidth) / 2,
            layout.ProcessLeft + (processHeight - HeaderWidth) / 2,
            layout.RightResourceLeft + (resourceSize - HeaderWidth) / 2,
            nodes,
            Array.Empty<BankerGraphEdgeVisual>());
        graph.SetEdgeRefreshAction(() => graph.SetEdges(BuildEdges(
            snapshot, layout, canvasHeight, processHeight, resourceSize, graph.Nodes,
            showAllocationEdges, showNeedEdges)));
        graph.RefreshEdges();
        return graph;
    }

    private static string GetAnimationSummary(BankerSnapshot snapshot, bool showNeedEdges)
    {
        if (snapshot.LastCompletedProcessId is not { } processId)
        {
            return "Khi một tiến trình qua safety check, hạt Need đi vào nút rồi Allocation quay về Work.";
        }

        var process = snapshot.Processes.FirstOrDefault(item => item.Id == processId);
        var hasVisibleNeed = showNeedEdges && process?.Need.Any(value => value > 0) == true;
        return hasVisibleNeed
            ? $"{processId}: hạt Need đi vào tiến trình, tiến trình pulse, rồi Allocation quay về Work."
            : $"{processId}: tiến trình hoàn tất; Allocation quay về Work.";
    }

    private static double GetProcessNodeHeight(BankerSnapshot snapshot)
    {
        var maxDegree = snapshot.Processes.Count == 0
            ? 0
            : snapshot.Processes.Max(process => Enumerable.Range(0, snapshot.ResourceNames.Count)
                .Count(resourceIndex => process.Allocation[resourceIndex] > 0 || process.Need[resourceIndex] > 0));
        return NodeSizeForDegree(maxDegree);
    }

    private static double GetResourceNodeSize(BankerSnapshot snapshot)
    {
        var maxDegree = 0;
        var maxDotRows = 0;
        for (var resourceIndex = 0; resourceIndex < snapshot.ResourceNames.Count; resourceIndex++)
        {
            var degree = snapshot.Processes.Count(process =>
                process.Allocation[resourceIndex] > 0 || process.Need[resourceIndex] > 0);
            maxDegree = Math.Max(maxDegree, degree);
            var total = snapshot.Available[resourceIndex] +
                        snapshot.Processes.Sum(process => process.Allocation[resourceIndex]);
            maxDotRows = Math.Max(maxDotRows,
                (int)Math.Ceiling(Math.Min(total, MaximumResourceDots) / (double)ResourceDotColumns));
        }

        return Math.Max(NodeSizeForDegree(maxDegree), 34 + maxDotRows * 10);
    }

    private static double NodeSizeForDegree(int degree) => Math.Max(
        MinimumNodeSize,
        2 * PortInset + Math.Max(0, degree - 1) * PortSpacing + 2 * ParallelPortOffset);

    private static double GetCanvasHeight(
        BankerSnapshot snapshot,
        BankerRagLayout layout,
        double processHeight,
        double resourceSize)
    {
        var processSpan = Math.Max(0, snapshot.Processes.Count - 1) *
                          Math.Max(LayoutRowSpacing, processHeight + NodeVerticalGap);
        var resourceSideCount = Math.Max(layout.LeftResourceOrder.Length, layout.RightResourceOrder.Length);
        var resourceSpan = Math.Max(0, resourceSideCount - 1) *
                           Math.Max(LayoutRowSpacing, resourceSize + NodeVerticalGap);
        return TopPadding + Math.Max(processSpan, resourceSpan) +
               Math.Max(processHeight, resourceSize) + BottomPadding;
    }

    private static BankerRagLayout OptimizeNodeOrder(
        BankerSnapshot snapshot,
        double processHeight,
        double resourceSize)
    {
        var processCount = snapshot.Processes.Count;
        var resourceCount = snapshot.ResourceNames.Count;
        var weights = new double[processCount, resourceCount];

        // The snapshot keeps the scenario's original Allocation and Need values even
        // after a process completes, so this topology remains fixed during playback.
        for (var processIndex = 0; processIndex < processCount; processIndex++)
        {
            var process = snapshot.Processes[processIndex];
            for (var resourceIndex = 0; resourceIndex < resourceCount; resourceIndex++)
            {
                if (process.Allocation[resourceIndex] > 0) weights[processIndex, resourceIndex]++;
                if (process.Need[resourceIndex] > 0) weights[processIndex, resourceIndex]++;
            }
        }

        var processOrder = Enumerable.Range(0, processCount).ToArray();
        var resourceOrder = Enumerable.Range(0, resourceCount).ToArray();
        var bestProcessOrder = (int[])processOrder.Clone();
        var bestResourceOrder = (int[])resourceOrder.Clone();
        var bestCrossings = CountCrossings(bestProcessOrder, bestResourceOrder, weights);

        for (var sweep = 0; sweep < BarycenterSweeps && bestCrossings > 0; sweep++)
        {
            processOrder = OrderByBarycenter(processOrder, resourceOrder, weights, reorderProcesses: true);
            resourceOrder = OrderByBarycenter(resourceOrder, processOrder, weights, reorderProcesses: false);

            var crossings = CountCrossings(processOrder, resourceOrder, weights);
            if (crossings < bestCrossings)
            {
                bestCrossings = crossings;
                bestProcessOrder = (int[])processOrder.Clone();
                bestResourceOrder = (int[])resourceOrder.Clone();
            }
        }

        ImproveWithAdjacentSwaps(bestProcessOrder, bestResourceOrder, weights);

        // Interleave the optimized resource order between the two outer columns.
        // This balances the graph while keeping nearby resource relationships apart.
        var leftResources = bestResourceOrder.Where((_, position) => position % 2 == 0).ToArray();
        var rightResources = bestResourceOrder.Where((_, position) => position % 2 != 0).ToArray();
        var columnGap = Math.Max(
            MinimumColumnGap,
            (MinimumCanvasWidth - 2 * OuterPadding - 2 * resourceSize - processHeight) / 2);
        var leftResourceLeft = OuterPadding;
        var processLeft = leftResourceLeft + resourceSize + columnGap;
        var rightResourceLeft = processLeft + processHeight + columnGap;
        var canvasWidth = Math.Max(MinimumCanvasWidth, rightResourceLeft + resourceSize + OuterPadding);

        return new BankerRagLayout(
            bestProcessOrder,
            leftResources,
            rightResources,
            leftResourceLeft,
            processLeft,
            rightResourceLeft,
            canvasWidth);
    }

    private static int[] OrderByBarycenter(
        IReadOnlyList<int> currentOrder,
        IReadOnlyList<int> oppositeOrder,
        double[,] weights,
        bool reorderProcesses)
    {
        var itemCount = reorderProcesses ? weights.GetLength(0) : weights.GetLength(1);
        var oppositeCount = reorderProcesses ? weights.GetLength(1) : weights.GetLength(0);
        var currentRanks = BuildRanks(currentOrder, itemCount);
        var oppositeRanks = BuildRanks(oppositeOrder, oppositeCount);

        return currentOrder
            .OrderBy(index => TotalWeight(index, weights, reorderProcesses) > 0 ? 0 : 1)
            .ThenBy(index => Barycenter(index, currentRanks[index], oppositeRanks, weights, reorderProcesses))
            .ThenBy(index => currentRanks[index])
            .ToArray();
    }

    private static double Barycenter(
        int index,
        int currentRank,
        IReadOnlyList<int> oppositeRanks,
        double[,] weights,
        bool reorderProcesses)
    {
        var weightedPosition = 0d;
        var totalWeight = 0d;
        for (var oppositeIndex = 0; oppositeIndex < oppositeRanks.Count; oppositeIndex++)
        {
            var weight = reorderProcesses
                ? weights[index, oppositeIndex]
                : weights[oppositeIndex, index];
            weightedPosition += oppositeRanks[oppositeIndex] * weight;
            totalWeight += weight;
        }

        return totalWeight == 0 ? currentRank : weightedPosition / totalWeight;
    }

    private static double TotalWeight(int index, double[,] weights, bool process)
    {
        var total = 0d;
        var length = process ? weights.GetLength(1) : weights.GetLength(0);
        for (var other = 0; other < length; other++)
        {
            total += process ? weights[index, other] : weights[other, index];
        }

        return total;
    }

    private static void ImproveWithAdjacentSwaps(int[] processOrder, int[] resourceOrder, double[,] weights)
    {
        for (var pass = 0; pass < Math.Max(processOrder.Length, resourceOrder.Length); pass++)
        {
            var improvedProcessOrder = TryAdjacentSwaps(processOrder, processOrder, resourceOrder, weights);
            var improvedResourceOrder = TryAdjacentSwaps(resourceOrder, processOrder, resourceOrder, weights);
            if (!improvedProcessOrder && !improvedResourceOrder)
            {
                break;
            }
        }
    }

    private static bool TryAdjacentSwaps(
        int[] order,
        int[] processOrder,
        int[] resourceOrder,
        double[,] weights)
    {
        var improved = false;
        var crossings = CountCrossings(processOrder, resourceOrder, weights);
        for (var index = 0; index < order.Length - 1; index++)
        {
            (order[index], order[index + 1]) = (order[index + 1], order[index]);
            var nextCrossings = CountCrossings(processOrder, resourceOrder, weights);
            if (nextCrossings < crossings)
            {
                crossings = nextCrossings;
                improved = true;
            }
            else
            {
                (order[index], order[index + 1]) = (order[index + 1], order[index]);
            }
        }

        return improved;
    }

    private static int CountCrossings(
        IReadOnlyList<int> processOrder,
        IReadOnlyList<int> resourceOrder,
        double[,] weights)
    {
        var processRanks = BuildRanks(processOrder, weights.GetLength(0));
        var resourceRanks = BuildRanks(resourceOrder, weights.GetLength(1));
        var crossingScore = 0;

        for (var firstProcess = 0; firstProcess < weights.GetLength(0); firstProcess++)
        {
            for (var secondProcess = firstProcess + 1; secondProcess < weights.GetLength(0); secondProcess++)
            {
                var upperProcess = processRanks[firstProcess] < processRanks[secondProcess]
                    ? firstProcess
                    : secondProcess;
                var lowerProcess = upperProcess == firstProcess ? secondProcess : firstProcess;

                for (var upperResource = 0; upperResource < weights.GetLength(1); upperResource++)
                {
                    var upperWeight = weights[upperProcess, upperResource];
                    if (upperWeight == 0) continue;

                    for (var lowerResource = 0; lowerResource < weights.GetLength(1); lowerResource++)
                    {
                        if (upperResource == lowerResource ||
                            resourceRanks[upperResource] < resourceRanks[lowerResource])
                        {
                            continue;
                        }

                        crossingScore += (int)(upperWeight * weights[lowerProcess, lowerResource]);
                    }
                }
            }
        }

        return crossingScore;
    }

    private static int[] BuildRanks(IReadOnlyList<int> order, int itemCount)
    {
        var ranks = new int[itemCount];
        for (var rank = 0; rank < order.Count; rank++)
        {
            ranks[order[rank]] = rank;
        }

        return ranks;
    }

    private static IReadOnlyList<BankerRagNodeVisual> BuildNodes(
        BankerSnapshot snapshot,
        BankerRagLayout layout,
        double canvasHeight,
        double processHeight,
        double resourceSize,
        bool showNeedEdges,
        IReadOnlyDictionary<string, Point>? nodePositions)
    {
        var nodes = new List<BankerRagNodeVisual>(snapshot.Processes.Count + snapshot.ResourceNames.Count);
        var leftGap = Math.Max(0, layout.ProcessLeft - layout.LeftResourceLeft - resourceSize);
        var rightGap = Math.Max(0, layout.RightResourceLeft - layout.ProcessLeft - processHeight);
        var leftResourceMaximum = layout.LeftResourceLeft + leftGap * 0.25;
        var processMinimum = layout.ProcessLeft - leftGap * 0.25;
        var processMaximum = layout.ProcessLeft + rightGap * 0.25;
        var rightResourceMinimum = layout.RightResourceLeft - rightGap * 0.25;
        for (var position = 0; position < layout.ProcessOrder.Length; position++)
        {
            var process = snapshot.Processes[layout.ProcessOrder[position]];
            var nodeKey = ProcessNodeKey(process.Id);
            var sequencePosition = snapshot.SafeSequence.ToList().IndexOf(process.Id) + 1;
            var need = FormatVector(snapshot.ResourceNames, process.Need);
            var allocation = FormatVector(snapshot.ResourceNames, process.Allocation);
            var pulseVersion = process.Id == snapshot.LastCompletedProcessId ? snapshot.StepNumber : -1;
            var pulseDelay = pulseVersion > 0 && showNeedEdges && process.Need.Any(value => value > 0)
                ? NeedFlowDurationMilliseconds
                : 0;
            var defaultTop = NodeTop(position, layout.ProcessOrder.Length, processHeight, canvasHeight);
            var nodePosition = ResolveNodePosition(nodeKey, layout.ProcessLeft, defaultTop,
                processMinimum, processMaximum, processHeight, canvasHeight, nodePositions);
            nodes.Add(new BankerRagNodeVisual(
                nodeKey,
                process.Id,
                process.IsFinished
                    ? sequencePosition > 0 ? $"XONG · {sequencePosition}" : "XONG"
                    : "CHƯA XONG",
                $"{process.Id} · {(process.IsFinished ? "đã hoàn tất" : "chưa hoàn tất")}\nAllocation: {allocation}\nNeed: {need}",
                IsResource: false,
                IsFinished: process.IsFinished,
                Left: nodePosition.X,
                Top: nodePosition.Y,
                Width: processHeight,
                Height: processHeight,
                MinimumLeft: processMinimum,
                MaximumLeft: processMaximum,
                MinimumTop: TopPadding,
                MaximumTop: Math.Max(TopPadding, canvasHeight - BottomPadding - processHeight),
                PulseVersion: pulseVersion,
                PulseDelayMilliseconds: pulseDelay,
                InstanceDots: Array.Empty<int>(),
                InstanceDotsOverflow: string.Empty));
        }

        foreach (var resourceColumn in new[]
                 {
                     (Order: layout.LeftResourceOrder, Left: layout.LeftResourceLeft,
                         MinimumLeft: layout.LeftResourceLeft, MaximumLeft: leftResourceMaximum),
                     (Order: layout.RightResourceOrder, Left: layout.RightResourceLeft,
                         MinimumLeft: rightResourceMinimum, MaximumLeft: layout.RightResourceLeft)
                 })
        {
            for (var position = 0; position < resourceColumn.Order.Length; position++)
            {
                var resourceIndex = resourceColumn.Order[position];
                var resourceName = snapshot.ResourceNames[resourceIndex];
                var nodeKey = ResourceNodeKey(resourceName);
                var total = snapshot.Available[resourceIndex] +
                            snapshot.Processes.Sum(process => process.Allocation[resourceIndex]);
                var shownDots = Math.Min(total, MaximumResourceDots);
                var defaultTop = NodeTop(position, resourceColumn.Order.Length, resourceSize, canvasHeight);
                var nodePosition = ResolveNodePosition(nodeKey, resourceColumn.Left, defaultTop,
                    resourceColumn.MinimumLeft, resourceColumn.MaximumLeft, resourceSize, canvasHeight, nodePositions);
                nodes.Add(new BankerRagNodeVisual(
                    nodeKey,
                    resourceName,
                    $"Work {snapshot.Work[resourceIndex]} / Σ {total}",
                    $"Tài nguyên {snapshot.ResourceNames[resourceIndex]} · Work hiện tại {snapshot.Work[resourceIndex]} / tổng {total}; mỗi chấm tương ứng một instance",
                    IsResource: true,
                    IsFinished: false,
                    Left: nodePosition.X,
                    Top: nodePosition.Y,
                    Width: resourceSize,
                    Height: resourceSize,
                    MinimumLeft: resourceColumn.MinimumLeft,
                    MaximumLeft: resourceColumn.MaximumLeft,
                    MinimumTop: TopPadding,
                    MaximumTop: Math.Max(TopPadding, canvasHeight - BottomPadding - resourceSize),
                    PulseVersion: -1,
                    PulseDelayMilliseconds: 0,
                    InstanceDots: Enumerable.Range(0, shownDots).ToArray(),
                    InstanceDotsOverflow: total > MaximumResourceDots
                        ? $"+{total - MaximumResourceDots} instance"
                        : string.Empty));
            }
        }

        return Array.AsReadOnly(nodes.ToArray());
    }

    private static IReadOnlyList<BankerGraphEdgeVisual> BuildEdges(
        BankerSnapshot snapshot,
        BankerRagLayout layout,
        double canvasHeight,
        double processHeight,
        double resourceSize,
        IReadOnlyList<BankerRagNodeVisual> graphNodes,
        bool showAllocationEdges,
        bool showNeedEdges)
    {
        var (leftProcessPortRanks, leftProcessPortCounts) = BuildProcessPortRanks(snapshot, layout.LeftResourceOrder);
        var (rightProcessPortRanks, rightProcessPortCounts) = BuildProcessPortRanks(snapshot, layout.RightResourceOrder);
        var (resourcePortRanks, resourcePortCounts) = BuildResourcePortRanks(snapshot, layout.ProcessOrder);
        var leftResourceSet = layout.LeftResourceOrder.ToHashSet();
        var nodeByKey = graphNodes.ToDictionary(node => node.NodeKey, StringComparer.Ordinal);
        var edges = new List<BankerGraphEdgeVisual>();
        var labelBounds = new List<Rect>();
        var labelIndex = 0;

        foreach (var processIndex in layout.ProcessOrder)
        {
            var process = snapshot.Processes[processIndex];
            var isLastCompleted = process.Id == snapshot.LastCompletedProcessId;
            if (process.IsFinished && !isLastCompleted)
            {
                continue;
            }

            var motionVersion = isLastCompleted ? snapshot.StepNumber : -1;
            var visibleNeedCount = showNeedEdges
                ? process.Need.Count(value => value > 0)
                : 0;
            var pulseDelay = visibleNeedCount > 0 ? NeedFlowDurationMilliseconds : 0;
            var allocationFlowDelay = pulseDelay + CompletionPulseDurationMilliseconds;
            var processNode = nodeByKey[ProcessNodeKey(process.Id)];
            foreach (var resourceIndex in layout.ResourceOrder)
            {
                var isLeftResource = leftResourceSet.Contains(resourceIndex);
                var sideProcessPortRanks = isLeftResource ? leftProcessPortRanks : rightProcessPortRanks;
                var sideProcessPortCounts = isLeftResource ? leftProcessPortCounts : rightProcessPortCounts;
                var allocated = process.Allocation[resourceIndex];
                var needed = process.Need[resourceIndex];
                var processPortRank = sideProcessPortRanks[processIndex][resourceIndex];
                var resourcePortRank = resourcePortRanks[resourceIndex][processIndex];
                var resourceNode = nodeByKey[ResourceNodeKey(snapshot.ResourceNames[resourceIndex])];
                var resourcePortX = isLeftResource
                    ? resourceNode.Left + resourceSize
                    : resourceNode.Left;
                var parallelOffset = allocated > 0 && needed > 0 ? ParallelPortOffset : 0;

                if (allocated > 0 && showAllocationEdges)
                {
                    var processPort = CirclePort(processNode.Left, processNode.Top, processHeight,
                        processPortRank, sideProcessPortCounts[processIndex], -parallelOffset,
                        onRightSide: !isLeftResource);
                    var resourceY = PortY(resourceNode.Top, resourceSize, resourcePortRank,
                        resourcePortCounts[resourceIndex], -parallelOffset);
                    edges.Add(CreateEdge(
                        snapshot.ResourceNames[resourceIndex], process.Id, $"A {allocated}",
                        true, resourcePortX, resourceY,
                        processPort.X, processPort.Y,
                        AllocationLaneOffset - parallelOffset, canvasHeight, labelBounds, labelIndex++,
                        process.IsFinished, isLastCompleted, motionVersion, allocationFlowDelay,
                        AllocationFlowDurationMilliseconds));
                }

                if (needed > 0 && showNeedEdges)
                {
                    var processPort = CirclePort(processNode.Left, processNode.Top, processHeight,
                        processPortRank, sideProcessPortCounts[processIndex], parallelOffset,
                        onRightSide: !isLeftResource);
                    var resourceY = PortY(resourceNode.Top, resourceSize, resourcePortRank,
                        resourcePortCounts[resourceIndex], parallelOffset);
                    edges.Add(CreateEdge(
                        process.Id, snapshot.ResourceNames[resourceIndex], $"N {needed}",
                        false, processPort.X, processPort.Y,
                        resourcePortX, resourceY,
                        NeedLaneOffset + parallelOffset, canvasHeight, labelBounds, labelIndex++,
                        process.IsFinished, isLastCompleted, motionVersion, 0,
                        NeedFlowDurationMilliseconds));
                }
            }
        }

        return Array.AsReadOnly(edges.ToArray());
    }

    private static BankerGraphEdgeVisual CreateEdge(
        string fromLabel,
        string toLabel,
        string edgeLabel,
        bool isAllocation,
        double startX,
        double startY,
        double endX,
        double endY,
        double routeOffset,
        double canvasHeight,
        ICollection<Rect> occupiedLabelBounds,
        int labelIndex,
        bool isReleased,
        bool isFlowing,
        long motionVersion,
        double flowDelayMilliseconds,
        double flowDurationMilliseconds)
    {
        const double arrowLength = 9;
        const double arrowHalfWidth = 4;
        const double labelHeight = 18;
        var direction = Math.Sign(endX - startX);
        var controlDistance = Math.Abs(endX - startX) * 0.38;
        var start = new Point(startX, startY);
        var control1 = new Point(startX + direction * controlDistance, startY + routeOffset);
        var control2 = new Point(endX - direction * controlDistance, endY + routeOffset);
        var end = new Point(endX, endY);
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new BezierSegment(control1, control2, end, true));
        var routeGeometry = new PathGeometry();
        routeGeometry.Figures.Add(figure);

        var angle = Math.Atan2(endY - control2.Y, endX - control2.X);
        var baseX = endX - arrowLength * Math.Cos(angle);
        var baseY = endY - arrowLength * Math.Sin(angle);
        var perpendicularX = arrowHalfWidth * Math.Sin(angle);
        var perpendicularY = -arrowHalfWidth * Math.Cos(angle);
        var arrowPoints = new PointCollection
        {
            new(endX, endY),
            new(baseX + perpendicularX, baseY + perpendicularY),
            new(baseX - perpendicularX, baseY - perpendicularY)
        };

        var labelWidth = Math.Clamp(edgeLabel.Length * 6.3 + 10, 36, 74);
        var labelPosition = FindLabelPosition(
            start, control1, control2, end, labelWidth, labelHeight, canvasHeight,
            occupiedLabelBounds, labelIndex);
        var bounds = new Rect(labelPosition.X, labelPosition.Y, labelWidth, labelHeight);
        occupiedLabelBounds.Add(new Rect(bounds.X - 3, bounds.Y - 2, bounds.Width + 6, bounds.Height + 4));

        var flowDescription = isFlowing
            ? isAllocation
                ? " Hạt chạy ngược cạnh để minh họa Allocation được trả về Work."
                : " Hạt chạy ngược claim để minh họa Work đáp ứng Need."
            : string.Empty;
        var releaseDescription = isReleased ? " Đường chuyển tiếp của tiến trình vừa hoàn tất." : string.Empty;

        return new BankerGraphEdgeVisual(
            fromLabel, toLabel, edgeLabel, isAllocation,
            startX, startY, endX, endY, routeGeometry,
            labelPosition.X, labelPosition.Y, labelWidth, labelHeight,
            arrowPoints,
            $"{fromLabel} → {toLabel} · {(isAllocation ? "Allocation" : "Need claim")}: {edgeLabel[2..]}{releaseDescription}{flowDescription}",
            isReleased,
            isFlowing,
            IsReverseFlow: true,
            motionVersion,
            flowDelayMilliseconds,
            flowDurationMilliseconds);
    }

    private static Point FindLabelPosition(
        Point start,
        Point control1,
        Point control2,
        Point end,
        double labelWidth,
        double labelHeight,
        double canvasHeight,
        IEnumerable<Rect> occupiedLabelBounds,
        int labelIndex)
    {
        double[] pathPositions = [0.16, 0.22, 0.30, 0.38, 0.46, 0.54, 0.62, 0.70, 0.78, 0.84];
        double[] verticalOffsets = [0, -12, 12, -24, 24, -36, 36];
        var occupied = occupiedLabelBounds.ToArray();
        var minimumX = Math.Min(start.X, end.X) + 8;
        var maximumX = Math.Max(start.X, end.X) - labelWidth - 8;
        if (maximumX < minimumX)
        {
            minimumX = (start.X + end.X - labelWidth) / 2;
            maximumX = minimumX;
        }
        var minimumY = TopPadding - labelHeight / 2;
        var maximumY = canvasHeight - BottomPadding - labelHeight / 2;
        var bestPosition = new Point(minimumX, minimumY);
        var bestScore = double.MaxValue;
        var preferredPosition = 0.18 + ((labelIndex * 0.61803398875) % 1) * 0.64;

        foreach (var pathPosition in pathPositions)
        {
            var pathPoint = CubicBezierPoint(start, control1, control2, end, pathPosition);
            var left = Math.Clamp(pathPoint.X - labelWidth / 2, minimumX, maximumX);
            foreach (var offset in verticalOffsets)
            {
                var top = Math.Clamp(pathPoint.Y + offset - labelHeight / 2, minimumY, maximumY);
                var candidate = new Rect(left, top, labelWidth, labelHeight);
                var overlaps = occupied.Count(bounds => bounds.IntersectsWith(candidate));
                var score = overlaps * 1000 + Math.Abs(pathPosition - preferredPosition) * 24 + Math.Abs(offset) * 0.5;
                if (score >= bestScore)
                {
                    continue;
                }

                bestScore = score;
                bestPosition = new Point(left, top);
            }
        }

        return bestPosition;
    }

    private static Point CubicBezierPoint(Point start, Point control1, Point control2, Point end, double t)
    {
        var inverse = 1 - t;
        return new Point(
            Math.Pow(inverse, 3) * start.X + 3 * Math.Pow(inverse, 2) * t * control1.X +
            3 * inverse * Math.Pow(t, 2) * control2.X + Math.Pow(t, 3) * end.X,
            Math.Pow(inverse, 3) * start.Y + 3 * Math.Pow(inverse, 2) * t * control1.Y +
            3 * inverse * Math.Pow(t, 2) * control2.Y + Math.Pow(t, 3) * end.Y);
    }

    private static double NodeTop(int position, int nodeCount, double nodeHeight, double canvasHeight)
    {
        if (nodeCount <= 1)
        {
            return (canvasHeight - nodeHeight) / 2;
        }

        var availableHeight = canvasHeight - TopPadding - BottomPadding - nodeHeight;
        return TopPadding + position * availableHeight / (nodeCount - 1);
    }

    private static Point ResolveNodePosition(
        string nodeKey,
        double defaultLeft,
        double defaultTop,
        double minimumLeft,
        double maximumLeft,
        double nodeHeight,
        double canvasHeight,
        IReadOnlyDictionary<string, Point>? nodePositions)
    {
        if (nodePositions?.TryGetValue(nodeKey, out var savedPosition) != true)
        {
            return new Point(defaultLeft, defaultTop);
        }

        var minimumTop = TopPadding;
        var maximumTop = Math.Max(minimumTop, canvasHeight - BottomPadding - nodeHeight);
        return new Point(
            Math.Clamp(savedPosition.X, minimumLeft, maximumLeft),
            Math.Clamp(savedPosition.Y, minimumTop, maximumTop));
    }

    private static string ProcessNodeKey(string processId) => $"process:{processId}";

    private static string ResourceNodeKey(string resourceName) => $"resource:{resourceName}";

    private static double PortY(double nodeTop, double nodeHeight, int portRank, int portCount, double offset)
    {
        if (portCount <= 1)
        {
            return nodeTop + nodeHeight / 2 + offset;
        }

        var inset = PortInset + Math.Abs(offset);
        var firstPort = nodeTop + inset;
        var lastPort = nodeTop + nodeHeight - inset;
        return firstPort + portRank * (lastPort - firstPort) / (portCount - 1) + offset;
    }

    private static Point CirclePort(
        double nodeLeft,
        double nodeTop,
        double diameter,
        int portRank,
        int portCount,
        double offset,
        bool onRightSide)
    {
        var y = PortY(nodeTop, diameter, portRank, portCount, offset);
        var centerX = nodeLeft + diameter / 2;
        var centerY = nodeTop + diameter / 2;
        var radius = diameter / 2;
        var verticalDistance = y - centerY;
        var horizontalDistance = Math.Sqrt(Math.Max(0, radius * radius - verticalDistance * verticalDistance));
        return new Point(centerX + (onRightSide ? horizontalDistance : -horizontalDistance), y);
    }

    private static (int[][] Ranks, int[] Counts) BuildProcessPortRanks(
        BankerSnapshot snapshot,
        IReadOnlyList<int> resourceOrder)
    {
        var ranks = new int[snapshot.Processes.Count][];
        var counts = new int[snapshot.Processes.Count];
        for (var processIndex = 0; processIndex < snapshot.Processes.Count; processIndex++)
        {
            ranks[processIndex] = new int[snapshot.ResourceNames.Count];
            Array.Fill(ranks[processIndex], -1);
            foreach (var resourceIndex in resourceOrder)
            {
                var process = snapshot.Processes[processIndex];
                if (process.Allocation[resourceIndex] <= 0 && process.Need[resourceIndex] <= 0)
                {
                    continue;
                }

                ranks[processIndex][resourceIndex] = counts[processIndex]++;
            }
        }

        return (ranks, counts);
    }

    private static (int[][] Ranks, int[] Counts) BuildResourcePortRanks(
        BankerSnapshot snapshot,
        IReadOnlyList<int> processOrder)
    {
        var ranks = new int[snapshot.ResourceNames.Count][];
        var counts = new int[snapshot.ResourceNames.Count];
        for (var resourceIndex = 0; resourceIndex < snapshot.ResourceNames.Count; resourceIndex++)
        {
            ranks[resourceIndex] = new int[snapshot.Processes.Count];
            Array.Fill(ranks[resourceIndex], -1);
            foreach (var processIndex in processOrder)
            {
                var process = snapshot.Processes[processIndex];
                if (process.Allocation[resourceIndex] <= 0 && process.Need[resourceIndex] <= 0)
                {
                    continue;
                }

                ranks[resourceIndex][processIndex] = counts[resourceIndex]++;
            }
        }

        return (ranks, counts);
    }

    private static string FormatVector(IReadOnlyList<string> resourceNames, IReadOnlyList<int> values) =>
        string.Join(", ", values.Select((value, index) => $"{resourceNames[index]}:{value}"));

    private sealed record BankerRagLayout(
        int[] ProcessOrder,
        int[] LeftResourceOrder,
        int[] RightResourceOrder,
        double LeftResourceLeft,
        double ProcessLeft,
        double RightResourceLeft,
        double CanvasWidth)
    {
        public IEnumerable<int> ResourceOrder => LeftResourceOrder.Concat(RightResourceOrder);
    }
}

public sealed class BankerRagGraphVisual : ObservableObject
{
    private IReadOnlyList<BankerGraphEdgeVisual> _edges;
    private Action? _refreshEdges;

    public BankerRagGraphVisual(
        double canvasWidth,
        double canvasHeight,
        string summary,
        double leftResourceHeaderLeft,
        double processHeaderLeft,
        double rightResourceHeaderLeft,
        IReadOnlyList<BankerRagNodeVisual> nodes,
        IReadOnlyList<BankerGraphEdgeVisual> edges)
    {
        CanvasWidth = canvasWidth;
        CanvasHeight = canvasHeight;
        Summary = summary;
        LeftResourceHeaderLeft = leftResourceHeaderLeft;
        ProcessHeaderLeft = processHeaderLeft;
        RightResourceHeaderLeft = rightResourceHeaderLeft;
        Nodes = nodes;
        _edges = edges;
    }

    public double CanvasWidth { get; }

    public double CanvasHeight { get; }

    public string Summary { get; }

    public double LeftResourceHeaderLeft { get; }

    public double ProcessHeaderLeft { get; }

    public double RightResourceHeaderLeft { get; }

    public IReadOnlyList<BankerRagNodeVisual> Nodes { get; }

    public IReadOnlyList<BankerGraphEdgeVisual> Edges
    {
        get => _edges;
        private set => SetProperty(ref _edges, value);
    }

    public bool MoveNode(string nodeKey, double horizontalChange, double verticalChange, out Point position)
    {
        var node = Nodes.FirstOrDefault(item => string.Equals(item.NodeKey, nodeKey, StringComparison.Ordinal));
        if (node is null || !double.IsFinite(horizontalChange) || !double.IsFinite(verticalChange))
        {
            position = default;
            return false;
        }

        var left = Math.Clamp(node.Left + horizontalChange, node.MinimumLeft, node.MaximumLeft);
        var top = Math.Clamp(node.Top + verticalChange, node.MinimumTop, node.MaximumTop);
        node.SetPosition(left, top);
        position = new Point(left, top);
        _refreshEdges?.Invoke();
        return true;
    }

    internal void SetEdgeRefreshAction(Action refreshEdges) => _refreshEdges = refreshEdges;

    internal void RefreshEdges() => _refreshEdges?.Invoke();

    internal void SetEdges(IReadOnlyList<BankerGraphEdgeVisual> edges) => Edges = edges;
}

public sealed partial class BankerRagNodeVisual : ObservableObject
{
    public BankerRagNodeVisual(
        string NodeKey,
        string Label,
        string SubLabel,
        string Details,
        bool IsResource,
        bool IsFinished,
        double Left,
        double Top,
        double Width,
        double Height,
        double MinimumLeft,
        double MaximumLeft,
        double MinimumTop,
        double MaximumTop,
        long PulseVersion,
        double PulseDelayMilliseconds,
        IReadOnlyList<int> InstanceDots,
        string InstanceDotsOverflow)
    {
        this.NodeKey = NodeKey;
        this.Label = Label;
        this.SubLabel = SubLabel;
        this.Details = Details;
        this.IsResource = IsResource;
        this.IsFinished = IsFinished;
        left = Left;
        top = Top;
        this.Width = Width;
        this.Height = Height;
        this.MinimumLeft = MinimumLeft;
        this.MaximumLeft = MaximumLeft;
        this.MinimumTop = MinimumTop;
        this.MaximumTop = MaximumTop;
        this.PulseVersion = PulseVersion;
        this.PulseDelayMilliseconds = PulseDelayMilliseconds;
        this.InstanceDots = InstanceDots;
        this.InstanceDotsOverflow = InstanceDotsOverflow;
    }

    public string NodeKey { get; }

    public string Label { get; }

    public string SubLabel { get; }

    public string Details { get; }

    public bool IsResource { get; }

    public bool IsFinished { get; }

    [ObservableProperty]
    private double left;

    [ObservableProperty]
    private double top;

    public double Width { get; }

    public double Height { get; }

    public double MinimumLeft { get; }

    public double MaximumLeft { get; }

    public double MinimumTop { get; }

    public double MaximumTop { get; }

    public long PulseVersion { get; }

    public double PulseDelayMilliseconds { get; }

    public IReadOnlyList<int> InstanceDots { get; }

    public string InstanceDotsOverflow { get; }

    internal void SetPosition(double newLeft, double newTop)
    {
        Left = newLeft;
        Top = newTop;
    }
}

public sealed record BankerRagNodeDragDelta(
    string NodeKey,
    double HorizontalChange,
    double VerticalChange);

public sealed record BankerGraphEdgeVisual(
    string FromLabel,
    string ToLabel,
    string EdgeLabel,
    bool IsAllocation,
    double StartX,
    double StartY,
    double EndX,
    double EndY,
    PathGeometry RouteGeometry,
    double LabelX,
    double LabelY,
    double LabelWidth,
    double LabelHeight,
    PointCollection ArrowPoints,
    string Details,
    bool IsReleased,
    bool IsFlowing,
    bool IsReverseFlow,
    long MotionVersion,
    double FlowDelayMilliseconds,
    double FlowDurationMilliseconds);
