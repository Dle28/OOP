using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

/// <summary>
/// Creates the family of domain modules used by one application composition.
/// </summary>
public interface ISimulationModuleFactory
{
    ISimulationModule<CpuSchedulingInput, CpuSimulationSnapshot> CreateCpuModule();

    ISimulationModule<SynchronizationInput, SynchronizationSnapshot> CreateSynchronizationModule();

    IBankerModule CreateBankerModule();

    ISimulationModule<VirtualMemoryInput, VirtualMemorySnapshot> CreateVirtualMemoryModule();
}
