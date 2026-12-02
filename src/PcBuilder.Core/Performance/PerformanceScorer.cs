using PcBuilder.Core.Models;

namespace PcBuilder.Core.Performance;

public enum PerformanceUseCase
{
    Gaming,
    VideoEditing,
    Office
}

public sealed record PerformanceScore(
    decimal Score,
    decimal CpuScore,
    decimal GpuScore,
    int MemoryPenalty,
    int StoragePenalty);

public sealed class PerformanceScorer
{
    public PerformanceScore? Estimate(Build build, PartCatalog catalog, PerformanceUseCase useCase)
    {
        if (!TryGetSelected<CpuPart>(build, catalog, SlotKind.Cpu, out var cpu) ||
            !TryGetSelected<GpuPart>(build, catalog, SlotKind.Gpu, out var gpu) ||
            cpu.PerfScore is not decimal cpuScore || gpu.PerfScore is not decimal gpuScore)
        {
            return null;
        }

        var (cpuWeight, gpuWeight) = useCase switch
        {
            PerformanceUseCase.Gaming => (0.3m, 0.7m),
            PerformanceUseCase.VideoEditing => (0.5m, 0.5m),
            PerformanceUseCase.Office => (0.7m, 0.3m),
            _ => throw new ArgumentOutOfRangeException(nameof(useCase), useCase, "Unsupported performance use case.")
        };

        var memoryPenalty = GetMemoryPenalty(build, catalog);
        var storagePenalty = GetStoragePenalty(build, catalog);
        var weightedScore = cpuWeight * cpuScore + gpuWeight * gpuScore - memoryPenalty - storagePenalty;

        return new PerformanceScore(Math.Clamp(weightedScore, 0m, 100m), cpuScore, gpuScore, memoryPenalty, storagePenalty);
    }

    private static int GetMemoryPenalty(Build build, PartCatalog catalog)
    {
        if (!TryGetSelected<MemoryPart>(build, catalog, SlotKind.Memory, out var memory) || memory.KitCapacityGb is not int capacity)
            return 0;

        return capacity < 16 ? 10 : capacity == 16 ? 3 : 0;
    }

    private static int GetStoragePenalty(Build build, PartCatalog catalog) =>
        TryGetSelected<StoragePart>(build, catalog, SlotKind.Storage, out var storage) &&
        storage.Kind.Equals("HDD", StringComparison.OrdinalIgnoreCase)
            ? 8
            : 0;

    private static bool TryGetSelected<TPart>(Build build, PartCatalog catalog, SlotKind slot, out TPart part)
        where TPart : Part
    {
        part = null!;
        var id = build.PartIds.GetValueOrDefault(slot);
        if (string.IsNullOrWhiteSpace(id) || catalog.Find(id) is not TPart selected)
            return false;

        part = selected;
        return true;
    }
}
