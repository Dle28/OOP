# Evidence for Chapter 5

## Revision and environment

- OOP revision: `0ee686998df8d80f0fa61994136a1e7a9b065f01` (`main`).
- Host OS: Ubuntu 26.04.1 LTS, kernel `7.0.0-48-generic`.
- .NET SDK/runtime: `10.0.116` / `10.0.16`.
- CPU: 11th Gen Intel Core i3-1115G4, 4 logical CPUs; available RAM reported by the OS: 7.0 GiB.
- Test framework/runner: xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, VSTest 18.0.2.

## Unit Test runs

Commands were run from the OOP repository root:

```sh
dotnet test tests/OsSim.Domain.Tests/OsSim.Domain.Tests.csproj \
  --logger 'trx;LogFileName=domain.trx' \
  --results-directory OsSim_Report/evidence/chapter05/test-results
dotnet test tests/OsSim.Application.Tests/OsSim.Application.Tests.csproj \
  --logger 'trx;LogFileName=application.trx' \
  --results-directory OsSim_Report/evidence/chapter05/test-results
```

The recorded run reports Domain 52/52 passed (0 failed, 0 skipped, 192 ms) and Application 45/45 passed (0 failed, 0 skipped, 555 ms). Full console logs and TRX files are in `test-results/`.

## Benchmark and independent references

The runner source is in `benchmark-runner/`; it references the existing Application project and makes no product-code changes. The exact source settings file is copied to `benchmark.json` from `assets/config/benchmark.json`.

```sh
dotnet run --project OsSim_Report/evidence/chapter05/benchmark-runner/BenchmarkRunner.csproj -- \
  OsSim_Report/evidence/chapter05/benchmark.json OsSim_Report/evidence/chapter05
```

`cpu-memory-benchmark.csv` and `cpu-memory-benchmark.json` contain 16 measured rows (N=32, 64, 128, 256; four CPU/page replacement combinations). Each row is the median of seven samples after one warm-up per N. The Application implementation measures wall time around `CpuMemoryModule.CreateSession`; `StepForward` and GUI rendering are outside the interval. The harness JSON also stores the direct FCFS and FIFO/LRU reference checks.

`figures/cpu-memory-benchmark.tex` is the chart source. Its four plotted series match the measured CSV values.

## Scope limitations

- The unit tests run headlessly on Linux. Avalonia UI evidence is from the existing Chapter 4 screenshots; an end-to-end GUI pass was not repeated for Chapter 5.
- WPF/Windows and UI save dialogs were not tested. Application export tests validate CSV/JSON serialization in memory; they do not prove file creation through the GUI. PNG UI export remains unverified.
- The existing fault-injection test runs in the Application test suite, but this evidence does not include a live debugger session, a red-then-green regression demonstration, or cross-member questioning.
