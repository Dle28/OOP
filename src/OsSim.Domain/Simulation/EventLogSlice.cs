using System.Collections;

namespace OsSim.Domain.Simulation;

/// <summary>
/// Read-only prefix view over a single immutable event list shared across a timeline trace.
/// Reduces trace event memory from O(N^2) snapshot copies to O(N).
/// </summary>
public sealed class EventLogSlice : IReadOnlyList<SimulationEvent>
{
    private readonly IReadOnlyList<SimulationEvent> _backing;
    private readonly int _count;

    public EventLogSlice(IReadOnlyList<SimulationEvent> backing, int count)
    {
        ArgumentNullException.ThrowIfNull(backing);
        if (count < 0 || count > backing.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Slice count must be within the backing list bounds.");
        }

        _backing = backing;
        _count = count;
    }

    public static EventLogSlice Empty { get; } = new(Array.Empty<SimulationEvent>(), 0);

    public int Count => _count;

    public SimulationEvent this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _backing[index];
        }
    }

    public IEnumerator<SimulationEvent> GetEnumerator()
    {
        for (var i = 0; i < _count; i++)
        {
            yield return _backing[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
