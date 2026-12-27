"""Standalone FCFS (First-Come, First-Served) CPU scheduling demo."""

from dataclasses import dataclass


@dataclass(frozen=True)
class Process:
    pid: str
    arrival: int
    burst: int


@dataclass(frozen=True)
class ScheduleResult:
    pid: str
    start: int
    completion: int
    turnaround: int
    waiting: int


def run_fcfs(processes: list[Process]) -> tuple[list[ScheduleResult], float, float]:
    """Compute Gantt intervals, turnaround, and waiting times for FCFS."""
    ordered = sorted(processes, key=lambda p: p.arrival)
    clock = 0
    results: list[ScheduleResult] = []

    for proc in ordered:
        start = max(clock, proc.arrival)
        completion = start + proc.burst
        turnaround = completion - proc.arrival
        waiting = turnaround - proc.burst
        results.append(ScheduleResult(proc.pid, start, completion, turnaround, waiting))
        clock = completion

    n = len(results)
    avg_wt = sum(r.waiting for r in results) / n if n else 0.0
    avg_tat = sum(r.turnaround for r in results) / n if n else 0.0
    return results, avg_wt, avg_tat


def main() -> None:
    workload = [Process("P0", 0, 3), Process("P1", 1, 2), Process("P2", 2, 1)]
    results, avg_wt, avg_tat = run_fcfs(workload)
    print("FCFS Schedule:")
    for r in results:
        print(f"  {r.pid}: [{r.start}, {r.completion}]  TAT={r.turnaround}  WT={r.waiting}")
    print(f"Average WT  = {avg_wt:.3f}")
    print(f"Average TAT = {avg_tat:.3f}")


if __name__ == "__main__":
    main()
