using System.Text.Json;
using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.CpuMemory;
using OsSim.Domain.Memory;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: BenchmarkRunner <benchmark.json> <output-directory>");
    return 2;
}

var configPath = Path.GetFullPath(args[0]);
var outputDirectory = Path.GetFullPath(args[1]);
Directory.CreateDirectory(outputDirectory);
var settings = CpuMemoryFiles.ParseBenchmark(File.ReadAllText(configPath))
    ?? throw new InvalidDataException("Benchmark configuration is invalid.");
var study = new CpuMemoryStudy(new CpuMemoryModule(new CpuSchedulingModule(), new VirtualMemoryModule()));
var rows = study.Benchmark(settings);
File.WriteAllText(Path.Combine(outputDirectory, "cpu-memory-benchmark.csv"), CpuMemoryFiles.BenchmarkCsv(rows));

var cpuInput = new CpuSchedulingInput(
[
    new CpuProcessInput("P0", 0, 3),
    new CpuProcessInput("P1", 1, 2),
    new CpuProcessInput("P2", 2, 1)
], CpuAlgorithm.Fcfs, ContextSwitchOverhead: 0);
var cpuSession = new CpuSchedulingModule().CreateSession(cpuInput).Session
    ?? throw new InvalidOperationException("FCFS reference input was rejected.");
while (cpuSession.CanStepForward)
{
    if (!cpuSession.StepForward().Succeeded)
    {
        throw new InvalidOperationException("FCFS reference simulation stopped unexpectedly.");
    }
}

var pageReferences = new ulong[] { 1, 2, 3, 1, 4, 2 };
var memoryResults = new[] { PageReplacementAlgorithm.Fifo, PageReplacementAlgorithm.Lru }
    .Select(algorithm =>
    {
        var session = new VirtualMemoryModule().CreateSession(
            new VirtualMemoryInput(pageReferences, 8, 1, 3, algorithm)).Session
            ?? throw new InvalidOperationException($"{algorithm} reference input was rejected.");
        while (session.CanStepForward)
        {
            if (!session.StepForward().Succeeded)
            {
                throw new InvalidOperationException($"{algorithm} reference simulation stopped unexpectedly.");
            }
        }

        return new { Algorithm = algorithm.ToString(), session.CurrentSnapshot.Metrics.PageFaults,
            Frames = session.CurrentSnapshot.Frames.Select(frame => frame.VirtualPageNumber).ToArray() };
    }).ToArray();

var metadata = new
{
    CreatedUtc = DateTimeOffset.UtcNow,
    SourceConfiguration = File.ReadAllText(configPath),
    Settings = settings,
    Measurement = "CpuMemoryStudy.Benchmark reports median wall-clock elapsed time around CpuMemoryModule.CreateSession only; StepForward playback and GUI rendering are outside the measured interval.",
    Runtime = Environment.Version.ToString(),
    OperatingSystem = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
    ProcessorCount = Environment.ProcessorCount,
    BenchmarkRows = rows,
    IndependentReferences = new
    {
        Fcfs = new
        {
            Input = new[] { new { Pid = "P0", Arrival = 0, Burst = 3 }, new { Pid = "P1", Arrival = 1, Burst = 2 }, new { Pid = "P2", Arrival = 2, Burst = 1 } },
            Gantt = cpuSession.CurrentSnapshot.GanttSegments,
            cpuSession.CurrentSnapshot.Metrics
        },
        VirtualMemory = new { References = pageReferences, Frames = 3, Policies = memoryResults }
    }
};
File.WriteAllText(Path.Combine(outputDirectory, "cpu-memory-benchmark.json"),
    JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(CpuMemoryFiles.BenchmarkCsv(rows));
Console.WriteLine("Independent-reference checks saved to cpu-memory-benchmark.json.");
return 0;
