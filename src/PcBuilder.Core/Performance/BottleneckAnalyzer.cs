using PcBuilder.Core.Models;

namespace PcBuilder.Core.Performance;

public enum BottleneckLevel
{
    Balanced,
    Note,
    Warning
}

public sealed record BottleneckEstimate(decimal Gap, BottleneckLevel Level, string Message);

public sealed class BottleneckAnalyzer
{
    public BottleneckEstimate? Analyze(Build build, PartCatalog catalog)
    {
        var cpuId = build.PartIds.GetValueOrDefault(SlotKind.Cpu);
        var gpuId = build.PartIds.GetValueOrDefault(SlotKind.Gpu);
        if (string.IsNullOrWhiteSpace(cpuId) || string.IsNullOrWhiteSpace(gpuId) ||
            catalog.Find(cpuId) is not CpuPart { PerfScore: decimal cpuScore } ||
            catalog.Find(gpuId) is not GpuPart { PerfScore: decimal gpuScore })
        {
            return null;
        }

        var gap = cpuScore - gpuScore;
        var magnitude = Math.Abs(gap);
        if (magnitude <= 15m)
            return new BottleneckEstimate(gap, BottleneckLevel.Balanced, "CPU and GPU scores are balanced. Bottleneck check is an estimate.");

        var weakerPart = gap > 0 ? "GPU" : "CPU";
        var status = magnitude <= 25m ? BottleneckLevel.Note : BottleneckLevel.Warning;
        var wording = status == BottleneckLevel.Note ? "may limit performance" : "is likely the limiting part";
        return new BottleneckEstimate(gap, status, $"{weakerPart} appears {magnitude:0.#} points behind and {wording}. Bottleneck check is an estimate.");
    }
}
