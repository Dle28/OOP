using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

/// <summary>
/// Default Abstract Factory for the four simulation modules.
/// </summary>
public sealed class DefaultSimulationModuleFactory : ISimulationModuleFactory
{
    public ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> CreateCpuModule() =>
        new CpuSchedulingModule();

    public ISimulationModule<SynchronizationInput, SynchronizationSnapshot> CreateSynchronizationModule() =>
        new SynchronizationModule();

    public IBankerModule CreateBankerModule() =>
        new BankerModule();

    public ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> CreateVirtualMemoryModule() =>
        new VirtualMemoryModule();
}
