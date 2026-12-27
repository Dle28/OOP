"""Standalone FIFO and LRU page replacement demo."""

from collections import deque


def simulate_fifo(references: list[int], frame_count: int) -> tuple[int, int]:
    """Return (page_faults, page_hits) using FIFO eviction."""
    frames: set[int] = set()
    order: deque[int] = deque()
    faults = 0
    hits = 0

    for page in references:
        if page in frames:
            hits += 1
            continue
        faults += 1
        if len(frames) == frame_count:
            victim = order.popleft()
            frames.remove(victim)
        frames.add(page)
        order.append(page)

    return faults, hits


def simulate_lru(references: list[int], frame_count: int) -> tuple[int, int]:
    """Return (page_faults, page_hits) using LRU eviction."""
    frames: list[int] = []
    last_used: dict[int, int] = {}
    faults = 0
    hits = 0

    for step, page in enumerate(references):
        if page in frames:
            hits += 1
            last_used[page] = step
            continue
        faults += 1
        if len(frames) == frame_count:
            victim = min(frames, key=lambda p: last_used[p])
            frames.remove(victim)
        frames.append(page)
        last_used[page] = step

    return faults, hits


def main() -> None:
    refs = [1, 2, 3, 1, 4, 2]
    f_faults, f_hits = simulate_fifo(refs, frame_count=3)
    l_faults, l_hits = simulate_lru(refs, frame_count=3)
    print(f"References: {refs} (frames=3)")
    print(f"FIFO -> Faults={f_faults}, Hits={f_hits}")
    print(f"LRU  -> Faults={l_faults}, Hits={l_hits}")


if __name__ == "__main__":
    main()
