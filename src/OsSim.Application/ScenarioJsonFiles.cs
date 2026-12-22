using System.Text.Json;
using System.Text.Json.Serialization;
using OsSim.Domain.Cpu;
using OsSim.Domain.Memory;
using OsSim.Domain.ResourceAllocation;
using OsSim.Domain.Simulation;
using OsSim.Domain.Synchronization;

namespace OsSim.Application;

public sealed record ScenarioEnvelope<TInput>(int SchemaVersion, string Module, string Name, TInput Input);

/// <summary>
/// Unified JSON import/export helper for all simulation modules.
/// Returns typed <see cref="SimulationError"/> on malformed input without throwing.
/// </summary>
public static class ScenarioJsonFiles
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize<TInput>(string moduleKey, string name, TInput input) =>
        JsonSerializer.Serialize(new ScenarioEnvelope<TInput>(CurrentSchemaVersion, moduleKey, name, input), Options);

    public static (TInput? Input, string? Name, SimulationError? Error) Deserialize<TInput>(
        string json,
        string expectedModuleKey) where TInput : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (null, null, Invalid("Nội dung JSON trống."));
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<ScenarioEnvelope<TInput>>(json, Options);
            if (envelope is null || envelope.Input is null)
            {
                return (null, null, Invalid("Cấu trúc JSON kịch bản không đầy đủ."));
            }

            if (envelope.SchemaVersion != CurrentSchemaVersion)
            {
                return (null, null, Invalid($"Chỉ hỗ trợ schemaVersion = {CurrentSchemaVersion}."));
            }

            if (!string.Equals(envelope.Module, expectedModuleKey, StringComparison.OrdinalIgnoreCase))
            {
                return (null, null, Invalid($"Tệp này thuộc mô-đun '{envelope.Module}', không phải '{expectedModuleKey}'."));
            }

            return (envelope.Input, envelope.Name, null);
        }
        catch (JsonException ex)
        {
            return (null, null, Invalid($"JSON không hợp lệ tại {ex.Path ?? "$"}: {ex.Message}"));
        }
    }

    public static string SerializeCpu(string name, CpuSchedulingInput input) => Serialize("cpu", name, input);
    public static (CpuSchedulingInput? Input, string? Name, SimulationError? Error) ParseCpu(string json) => Deserialize<CpuSchedulingInput>(json, "cpu");

    public static string SerializeSynchronization(string name, SynchronizationInput input) => Serialize("synchronization", name, input);
    public static (SynchronizationInput? Input, string? Name, SimulationError? Error) ParseSynchronization(string json) => Deserialize<SynchronizationInput>(json, "synchronization");

    public static string SerializeBanker(string name, BankerInput input) => Serialize("banker", name, input);
    public static (BankerInput? Input, string? Name, SimulationError? Error) ParseBanker(string json) => Deserialize<BankerInput>(json, "banker");

    public static string SerializeVirtualMemory(string name, VirtualMemoryInput input) => Serialize("memory", name, input);
    public static (VirtualMemoryInput? Input, string? Name, SimulationError? Error) ParseVirtualMemory(string json) => Deserialize<VirtualMemoryInput>(json, "memory");

    private static SimulationError Invalid(string message) => new(SimulationErrorCode.InvalidInput, message);
}
