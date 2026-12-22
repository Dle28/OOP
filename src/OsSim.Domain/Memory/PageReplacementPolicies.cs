namespace OsSim.Domain.Memory;

public sealed class FifoPageReplacementPolicy : IPageReplacementPolicy
{
    public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.Fifo;

    public PageReplacementDecision SelectVictim(
        IReadOnlyList<PageFrameSnapshot> occupiedFrames,
        IReadOnlyList<ulong> futurePageReferences,
        int clockHand) =>
        new(occupiedFrames.MinBy(frame => frame.LoadedOrder)!.Index, Array.Empty<int>(), clockHand);
}

public sealed class LruPageReplacementPolicy : IPageReplacementPolicy
{
    public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.Lru;

    public PageReplacementDecision SelectVictim(
        IReadOnlyList<PageFrameSnapshot> occupiedFrames,
        IReadOnlyList<ulong> futurePageReferences,
        int clockHand) =>
        new(occupiedFrames.MinBy(frame => frame.LastAccessOrder)!.Index, Array.Empty<int>(), clockHand);
}

public sealed class OptimalPageReplacementPolicy : IPageReplacementPolicy
{
    public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.Optimal;

    public PageReplacementDecision SelectVictim(
        IReadOnlyList<PageFrameSnapshot> occupiedFrames,
        IReadOnlyList<ulong> futurePageReferences,
        int clockHand)
    {
        var victim = occupiedFrames
            .Select(frame => new
            {
                Frame = frame,
                NextUse = FindNextUse(futurePageReferences, frame.VirtualPageNumber!.Value)
            })
            .OrderByDescending(item => item.NextUse ?? int.MaxValue)
            .ThenBy(item => item.Frame.Index)
            .First();
        return new PageReplacementDecision(victim.Frame.Index, Array.Empty<int>(), clockHand);
    }

    private static int? FindNextUse(IReadOnlyList<ulong> future, ulong page)
    {
        for (var index = 0; index < future.Count; index++)
        {
            if (future[index] == page)
            {
                return index;
            }
        }

        return null;
    }
}

public sealed class ClockPageReplacementPolicy : IPageReplacementPolicy
{
    public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.Clock;

    public PageReplacementDecision SelectVictim(
        IReadOnlyList<PageFrameSnapshot> occupiedFrames,
        IReadOnlyList<ulong> futurePageReferences,
        int clockHand)
    {
        var byIndex = occupiedFrames.ToDictionary(frame => frame.Index);
        var frameCount = byIndex.Keys.Max() + 1;
        var cleared = new HashSet<int>();
        var hand = clockHand;
        while (true)
        {
            if (!byIndex.TryGetValue(hand, out var frame))
            {
                hand = (hand + 1) % frameCount;
                continue;
            }

            if (!frame.Referenced || cleared.Contains(frame.Index))
            {
                return new PageReplacementDecision(frame.Index, Array.AsReadOnly(cleared.Order().ToArray()), (frame.Index + 1) % frameCount);
            }

            cleared.Add(frame.Index);
            hand = (hand + 1) % frameCount;
        }
    }
}

/// <summary>
/// Enhanced Second-Chance (Enhanced Clock) using (R, M) bits:
/// Pass 1: find (R=0, M=0) without clearing R.
/// Pass 2: find (R=0, M=1), clearing R on scanned frames.
/// Repeat passes with cleared R bits if needed.
/// </summary>
public sealed class EnhancedClockPageReplacementPolicy : IPageReplacementPolicy
{
    public PageReplacementAlgorithm Algorithm => PageReplacementAlgorithm.EnhancedClock;

    public PageReplacementDecision SelectVictim(
        IReadOnlyList<PageFrameSnapshot> occupiedFrames,
        IReadOnlyList<ulong> futurePageReferences,
        int clockHand)
    {
        var byIndex = occupiedFrames.ToDictionary(frame => frame.Index);
        var frameCount = byIndex.Keys.Max() + 1;
        var cleared = new HashSet<int>();
        var start = ((clockHand % frameCount) + frameCount) % frameCount;

        for (var round = 0; round < 2; round++)
        {
            // Class (0, 0): unreferenced and clean
            for (var step = 0; step < frameCount; step++)
            {
                var idx = (start + step) % frameCount;
                if (!byIndex.TryGetValue(idx, out var frame)) continue;
                var effectiveRef = frame.Referenced && !cleared.Contains(idx);
                if (!effectiveRef && !frame.Dirty)
                {
                    return new PageReplacementDecision(idx, Array.AsReadOnly(cleared.Order().ToArray()), (idx + 1) % frameCount);
                }
            }

            // Class (0, 1): unreferenced and dirty; clear R while scanning
            for (var step = 0; step < frameCount; step++)
            {
                var idx = (start + step) % frameCount;
                if (!byIndex.TryGetValue(idx, out var frame)) continue;
                var effectiveRef = frame.Referenced && !cleared.Contains(idx);
                if (!effectiveRef && frame.Dirty)
                {
                    return new PageReplacementDecision(idx, Array.AsReadOnly(cleared.Order().ToArray()), (idx + 1) % frameCount);
                }

                if (frame.Referenced)
                {
                    cleared.Add(idx);
                }
            }
        }

        var fallback = byIndex[byIndex.Keys.Order().First()];
        return new PageReplacementDecision(fallback.Index, Array.AsReadOnly(cleared.Order().ToArray()), (fallback.Index + 1) % frameCount);
    }
}
