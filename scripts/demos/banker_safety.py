"""Standalone Banker's Algorithm safety-check and request demo."""


def compute_need(max_demand: list[list[int]], allocation: list[list[int]]) -> list[list[int]]:
    """Compute Need = Max - Allocation for each process."""
    return [
        [max_demand[i][j] - allocation[i][j] for j in range(len(max_demand[i]))]
        for i in range(len(max_demand))
    ]


def check_safety(
    available: list[int],
    allocation: list[list[int]],
    max_demand: list[list[int]],
) -> tuple[bool, list[int]]:
    """Return (is_safe, safe_sequence_indices)."""
    n = len(allocation)
    m = len(available)
    need = compute_need(max_demand, allocation)
    work = available.copy()
    finished = [False] * n
    sequence: list[int] = []

    while len(sequence) < n:
        progressed = False
        for i in range(n):
            if finished[i]:
                continue
            if all(need[i][j] <= work[j] for j in range(m)):
                for j in range(m):
                    work[j] += allocation[i][j]
                finished[i] = True
                sequence.append(i)
                progressed = True
        if not progressed:
            return False, []

    return True, sequence


def main() -> None:
    available = [3, 3, 2]
    allocation = [[0, 1, 0], [2, 0, 0], [3, 0, 2], [2, 1, 1], [0, 0, 2]]
    max_demand = [[7, 5, 3], [3, 2, 2], [9, 0, 2], [2, 2, 2], [4, 3, 3]]
    safe, seq = check_safety(available, allocation, max_demand)
    labels = [f"P{i}" for i in seq]
    print(f"Safe: {safe}, Sequence: {' -> '.join(labels)}")


if __name__ == "__main__":
    main()
