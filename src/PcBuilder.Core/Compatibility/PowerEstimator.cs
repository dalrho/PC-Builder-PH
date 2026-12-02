using PcBuilder.Core.Models;

namespace PcBuilder.Core.Compatibility;

public sealed record PowerEstimate(int LoadW, int? RecommendedPsuW);

public sealed class PowerEstimator
{
    private static readonly int[] StandardPsuSizes = [450, 500, 550, 650, 750, 850, 1000, 1200];

    public PowerEstimate? Estimate(Build build, PartCatalog catalog)
    {
        if (!TryGetSelected<CpuPart>(build, catalog, SlotKind.Cpu, out var cpu) ||
            !TryGetSelected<GpuPart>(build, catalog, SlotKind.Gpu, out var gpu))
            return null;

        var cpuPower = cpu.MaxPowerW ?? cpu.TdpW;
        if (cpuPower is null || gpu.TdpW is null)
            return null;

        var load = cpuPower.Value + gpu.TdpW.Value + 80;
        var target = Math.Ceiling(load * 1.3);
        var recommended = StandardPsuSizes.FirstOrDefault(size => size >= target);
        return new PowerEstimate(load, recommended == 0 ? null : recommended);
    }

    private static bool TryGetSelected<TPart>(
        Build build,
        PartCatalog catalog,
        SlotKind slot,
        out TPart part)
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
