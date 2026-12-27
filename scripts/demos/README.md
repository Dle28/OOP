# Standalone OS Algorithm Demos

Three small Python 3 scripts (standard library only) for independently checking basic OS algorithm examples outside the .NET solution:

- `fcfs_scheduler.py` — FCFS CPU scheduling (`P0(0,3), P1(1,2), P2(2,1)`).
- `page_replacement.py` — FIFO and LRU page replacement (`frames=3`, `[1, 2, 3, 1, 4, 2]`).
- `banker_safety.py` — Banker's Algorithm safety check (`Available=[3, 3, 2]`, 5 processes).

## Run

From the repository root:

```bash
python3 scripts/demos/fcfs_scheduler.py
python3 scripts/demos/page_replacement.py
python3 scripts/demos/banker_safety.py
```

These scripts are independent helpers and do not affect `OsSim.slnx` or `OsSim_Report`.
