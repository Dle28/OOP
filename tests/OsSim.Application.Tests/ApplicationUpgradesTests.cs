using OsSim.Application;
using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application.Tests;

public sealed class ApplicationUpgradesTests
{
    [Fact]
    public void Workload_generator_is_deterministic_for_same_seed()
    {
        var cpuA = WorkloadGenerator.GenerateCpuProcesses(123, 5, includeIoBursts: true);
        var cpuB = WorkloadGenerator.GenerateCpuProcesses(123, 5, includeIoBursts: true);
        Assert.Equal(cpuA.Select(p => p.Id), cpuB.Select(p => p.Id));
        Assert.Equal(cpuA.Select(p => p.ArrivalTime), cpuB.Select(p => p.ArrivalTime));

        var (addrA, kindA) = WorkloadGenerator.GenerateVirtualMemoryTrace(99, 20, useLocality: true);
        var (addrB, kindB) = WorkloadGenerator.GenerateVirtualMemoryTrace(99, 20, useLocality: true);
        Assert.Equal(addrA, addrB);
        Assert.Equal(kindA, kindB);
    }

    [Fact]
    public void Banker_generator_with_prefer_safe_produces_safe_scenario()
    {
        var input = WorkloadGenerator.GenerateBankerScenario(42, 5, 3, preferSafe: true);
        var session = new BankerModule().CreateSession(input).Session!;
        while (session.CanStepForward) session.StepForward();
        Assert.Equal(BankerRunState.Safe, session.CurrentSnapshot.State);
    }

    [Fact]
    public void Scenario_json_round_trips_and_rejects_module_mismatch()
    {
        var cpuInput = SimulationPresets.Cpu[0].Input;
        var json = ScenarioJsonFiles.SerializeCpu("Test", cpuInput);
        var parsed = ScenarioJsonFiles.ParseCpu(json);
        Assert.Null(parsed.Error);
        Assert.NotNull(parsed.Input);
        Assert.Equal(cpuInput.Processes.Count, parsed.Input!.Processes.Count);

        var wrong = ScenarioJsonFiles.ParseBanker(json);
        Assert.NotNull(wrong.Error);
        Assert.Equal(SimulationErrorCode.InvalidInput, wrong.Error!.Code);
    }

    [Fact]
    public void Cpu_comparison_service_compares_all_six_algorithms()
    {
        var catalog = new SimulationCatalog();
        var processes = SimulationPresets.Cpu[0].Input.Processes;
        var result = CpuComparisonService.CompareAll(catalog, processes, timeQuantum: 2, contextSwitchOverhead: 0.5m);
        Assert.True(result.Succeeded);
        Assert.Equal(6, result.Rows.Count);
        Assert.True(result.AxisEnd > 0);
    }

    [Fact]
    public void All_curated_presets_validate_and_create_sessions()
    {
        var catalog = new SimulationCatalog();
        foreach (var preset in SimulationPresets.Cpu)
        {
            Assert.True(catalog.CreateCpuSession(preset.Input).Succeeded, preset.Key);
        }

        foreach (var preset in SimulationPresets.Synchronization)
        {
            Assert.True(catalog.CreateSynchronizationSession(preset.Input).Succeeded, preset.Key);
        }

        foreach (var preset in SimulationPresets.Banker)
        {
            Assert.True(catalog.CreateBankerSession(preset.Input).Succeeded, preset.Key);
        }

        foreach (var preset in SimulationPresets.VirtualMemory)
        {
            Assert.True(catalog.CreateVirtualMemorySession(preset.Input).Succeeded, preset.Key);
        }
    }
}
