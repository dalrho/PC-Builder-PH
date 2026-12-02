using System.Text.RegularExpressions;
using PcBuilder.Core.Models;

namespace PcBuilder.Core.Compatibility;

internal static class RuleSupport
{
    public static RuleResult Waiting(string id, SlotKind a, SlotKind b, string message) =>
        new(id, RuleStatus.Waiting, message, a, b);

    public static RuleResult Missing(string id, SlotKind slotA, SlotKind slotB, string partName) =>
        new(id, RuleStatus.Error, $"Selected {partName} is no longer in the catalog.", slotA, slotB);

    public static RuleResult Result(string id, RuleStatus status, string message, SlotKind a, SlotKind b) =>
        new(id, status, message, a, b);

    public static string? Id(Build build, SlotKind slot) => build.PartIds.GetValueOrDefault(slot);

    public static RuleResult? ValidatePair<TA, TB>(
        Build build,
        PartCatalog catalog,
        string ruleId,
        SlotKind slotA,
        SlotKind slotB,
        string labelA,
        string labelB,
        out TA? partA,
        out TB? partB)
        where TA : Part
        where TB : Part
    {
        partA = null;
        partB = null;
        var idA = Id(build, slotA);
        var idB = Id(build, slotB);
        if (string.IsNullOrWhiteSpace(idA) || string.IsNullOrWhiteSpace(idB))
        {
            var waitingFor = new List<string>();
            if (string.IsNullOrWhiteSpace(idA)) waitingFor.Add(labelA);
            if (string.IsNullOrWhiteSpace(idB)) waitingFor.Add(labelB);
            return Waiting(ruleId, slotA, slotB, $"Waiting for {string.Join(" and ", waitingFor)}.");
        }

        var foundA = catalog.Find(idA);
        var foundB = catalog.Find(idB);
        if (foundA is not TA)
            return Missing(ruleId, slotA, slotB, labelA);
        if (foundB is not TB)
            return Missing(ruleId, slotA, slotB, labelB);

        partA = (TA)foundA;
        partB = (TB)foundB;
        return null;
    }

    public static RuleResult UnknownSpec(string id, SlotKind a, SlotKind b, string spec) =>
        Result(id, RuleStatus.Note, $"Cannot verify compatibility because {spec} is missing from the catalog data.", a, b);

    public static bool Same(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) &&
        !string.IsNullOrWhiteSpace(right) &&
        left.Equals(right, StringComparison.OrdinalIgnoreCase);

    public static bool Contains(IEnumerable<string> values, string? candidate) =>
        !string.IsNullOrWhiteSpace(candidate) &&
        values.Any(value => Same(value, candidate));

    public static bool TryConnectorCount(string connector, out int count)
    {
        var match = Regex.Match(connector, @"^(\d+)\s*x\s*8\s*pin$", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out count))
            return true;
        if (connector.Contains("8", StringComparison.OrdinalIgnoreCase))
        {
            count = 1;
            return true;
        }
        count = 0;
        return false;
    }
}

public sealed class CpuSocketRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<CpuPart, MotherboardPart>(build, catalog, "R1", SlotKind.Cpu, SlotKind.Motherboard, "CPU", "motherboard", out var cpu, out var board);
        if (result is not null) return result;
        if (string.IsNullOrWhiteSpace(cpu!.Socket) || string.IsNullOrWhiteSpace(board!.Socket))
            return RuleSupport.UnknownSpec("R1", SlotKind.Cpu, SlotKind.Motherboard, "CPU or motherboard socket");
        var matches = RuleSupport.Same(cpu.Socket, board.Socket);
        return RuleSupport.Result("R1", matches ? RuleStatus.Pass : RuleStatus.Error,
            matches ? $"CPU socket {cpu.Socket} matches the motherboard." : $"CPU socket {cpu.Socket} does not match motherboard socket {board.Socket}.",
            SlotKind.Cpu, SlotKind.Motherboard);
    }
}

public sealed class MemoryTypeRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<MemoryPart, MotherboardPart>(build, catalog, "R2", SlotKind.Memory, SlotKind.Motherboard, "memory", "motherboard", out var memory, out var board);
        if (result is not null) return result;
        if (string.IsNullOrWhiteSpace(memory!.RamType) || string.IsNullOrWhiteSpace(board!.RamType))
            return RuleSupport.UnknownSpec("R2", SlotKind.Memory, SlotKind.Motherboard, "memory type");
        var matches = RuleSupport.Same(memory.RamType, board.RamType);
        return RuleSupport.Result("R2", matches ? RuleStatus.Pass : RuleStatus.Error,
            matches ? $"{memory.RamType} memory matches the motherboard." : $"{memory.RamType} memory does not match the motherboard's {board.RamType} support.",
            SlotKind.Memory, SlotKind.Motherboard);
    }
}

public sealed class MemoryCapacityRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<MemoryPart, MotherboardPart>(build, catalog, "R3", SlotKind.Memory, SlotKind.Motherboard, "memory", "motherboard", out var memory, out var board);
        if (result is not null) return result;
        if (memory!.Modules is null || memory.KitCapacityGb is null || board!.RamSlots is null || board.MaxRamGb is null)
            return RuleSupport.UnknownSpec("R3", SlotKind.Memory, SlotKind.Motherboard, "module count or memory capacity");
        var exceedsSlots = memory.Modules > board.RamSlots;
        var exceedsCapacity = memory.KitCapacityGb > board.MaxRamGb;
        if (!exceedsSlots && !exceedsCapacity)
            return RuleSupport.Result("R3", RuleStatus.Pass, $"{memory.Modules} module(s), {memory.KitCapacityGb} GB total, fit the board's {board.RamSlots} slots and {board.MaxRamGb} GB limit.", SlotKind.Memory, SlotKind.Motherboard);
        var reason = exceedsSlots
            ? $"{memory.Modules} memory modules exceed the board's {board.RamSlots} slots."
            : $"{memory.KitCapacityGb} GB exceeds the board's {board.MaxRamGb} GB memory limit.";
        return RuleSupport.Result("R3", RuleStatus.Error, reason, SlotKind.Memory, SlotKind.Motherboard);
    }
}

public sealed class MotherboardFormFactorRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<MotherboardPart, CasePart>(build, catalog, "R4", SlotKind.Motherboard, SlotKind.Case, "motherboard", "case", out var board, out var pcCase);
        if (result is not null) return result;
        if (string.IsNullOrWhiteSpace(board!.FormFactor) || pcCase!.SupportedForms.Count == 0)
            return RuleSupport.UnknownSpec("R4", SlotKind.Motherboard, SlotKind.Case, "motherboard form factor or case support");
        var fits = RuleSupport.Contains(pcCase.SupportedForms, board.FormFactor);
        return RuleSupport.Result("R4", fits ? RuleStatus.Pass : RuleStatus.Error,
            fits ? $"{board.FormFactor} motherboard fits the case." : $"The case does not support {board.FormFactor} motherboards.",
            SlotKind.Motherboard, SlotKind.Case);
    }
}

public sealed class GpuClearanceRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<GpuPart, CasePart>(build, catalog, "R5", SlotKind.Gpu, SlotKind.Case, "GPU", "case", out var gpu, out var pcCase);
        if (result is not null) return result;
        if (gpu!.LengthMm is null || pcCase!.MaxGpuMm is null)
            return RuleSupport.UnknownSpec("R5", SlotKind.Gpu, SlotKind.Case, "GPU length or case clearance");
        var excess = gpu.LengthMm.Value - pcCase.MaxGpuMm.Value;
        if (excess <= 0)
            return RuleSupport.Result("R5", RuleStatus.Pass, $"GPU length {gpu.LengthMm} mm fits the case's {pcCase.MaxGpuMm} mm clearance.", SlotKind.Gpu, SlotKind.Case);
        if (excess <= 10)
            return RuleSupport.Result("R5", RuleStatus.Note, $"GPU is {excess} mm longer than the case clearance; check exact fit and cable space.", SlotKind.Gpu, SlotKind.Case);
        return RuleSupport.Result("R5", RuleStatus.Error, $"GPU is {excess} mm longer than the case clearance.", SlotKind.Gpu, SlotKind.Case);
    }
}

public sealed class CoolerClearanceRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<CoolerPart, CasePart>(build, catalog, "R6", SlotKind.Cooler, SlotKind.Case, "cooler", "case", out var cooler, out var pcCase);
        if (result is not null) return result;
        if (RuleSupport.Same(cooler!.Kind, "Air"))
        {
            if (cooler.HeightMm is null || pcCase!.MaxCoolerMm is null)
                return RuleSupport.UnknownSpec("R6", SlotKind.Cooler, SlotKind.Case, "air cooler height or case clearance");
            var fits = cooler.HeightMm <= pcCase.MaxCoolerMm;
            return RuleSupport.Result("R6", fits ? RuleStatus.Pass : RuleStatus.Error,
                fits ? $"Air cooler height {cooler.HeightMm} mm fits the case." : $"Air cooler is {cooler.HeightMm - pcCase.MaxCoolerMm} mm taller than the case clearance.",
                SlotKind.Cooler, SlotKind.Case);
        }
        if (RuleSupport.Same(cooler.Kind, "AIO"))
        {
            if (cooler.RadiatorMm is null || pcCase!.RadiatorSupport.Count == 0)
                return RuleSupport.UnknownSpec("R6", SlotKind.Cooler, SlotKind.Case, "AIO radiator size or case support");
            var supported = pcCase.RadiatorSupport.Any(size => int.TryParse(size, out var parsed) && parsed == cooler.RadiatorMm);
            return RuleSupport.Result("R6", supported ? RuleStatus.Pass : RuleStatus.Error,
                supported ? $"The case supports a {cooler.RadiatorMm} mm radiator." : $"The case does not list support for a {cooler.RadiatorMm} mm radiator.",
                SlotKind.Cooler, SlotKind.Case);
        }
        return RuleSupport.Result("R6", RuleStatus.Note, $"Cooler type '{cooler.Kind}' is not recognized for clearance checks.", SlotKind.Cooler, SlotKind.Case);
    }
}

public sealed class CoolerSocketRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<CoolerPart, CpuPart>(build, catalog, "R7", SlotKind.Cooler, SlotKind.Cpu, "cooler", "CPU", out var cooler, out var cpu);
        if (result is not null) return result;
        if (string.IsNullOrWhiteSpace(cpu!.Socket) || cooler!.Sockets.Count == 0)
            return RuleSupport.UnknownSpec("R7", SlotKind.Cooler, SlotKind.Cpu, "CPU socket or cooler socket support");
        var supported = RuleSupport.Contains(cooler.Sockets, cpu.Socket);
        return RuleSupport.Result("R7", supported ? RuleStatus.Pass : RuleStatus.Error,
            supported ? $"Cooler supports the CPU's {cpu.Socket} socket." : $"Cooler does not list support for the CPU's {cpu.Socket} socket.",
            SlotKind.Cooler, SlotKind.Cpu);
    }
}

public sealed class StorageCompatibilityRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<StoragePart, MotherboardPart>(build, catalog, "R8", SlotKind.Storage, SlotKind.Motherboard, "storage", "motherboard", out var storage, out var board);
        if (result is not null) return result;
        var isNvme = storage!.Kind.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                     storage.Interface.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                     storage.FormFactor.Contains("M.2", StringComparison.OrdinalIgnoreCase);
        var isSata = storage.Kind.Contains("SATA", StringComparison.OrdinalIgnoreCase) ||
                     storage.Interface.Contains("SATA", StringComparison.OrdinalIgnoreCase);
        if (isNvme)
        {
            if (board!.M2Slots is null)
                return RuleSupport.UnknownSpec("R8", SlotKind.Storage, SlotKind.Motherboard, "motherboard M.2 slot count");
            var fits = board.M2Slots > 0;
            return RuleSupport.Result("R8", fits ? RuleStatus.Pass : RuleStatus.Error,
                fits ? $"The motherboard has an M.2 slot for this NVMe drive." : "The motherboard has no M.2 slots for this NVMe drive.",
                SlotKind.Storage, SlotKind.Motherboard);
        }
        if (isSata)
        {
            if (board!.SataPorts is null)
                return RuleSupport.UnknownSpec("R8", SlotKind.Storage, SlotKind.Motherboard, "motherboard SATA port count");
            var fits = board.SataPorts > 0;
            return RuleSupport.Result("R8", fits ? RuleStatus.Pass : RuleStatus.Error,
                fits ? "The motherboard has a SATA port for this drive." : "The motherboard has no SATA ports for this drive.",
                SlotKind.Storage, SlotKind.Motherboard);
        }
        return RuleSupport.Result("R8", RuleStatus.Note, "Storage interface is not recognized; fit could not be verified.", SlotKind.Storage, SlotKind.Motherboard);
    }
}

public sealed class PsuCapacityRule(PowerEstimator powerEstimator) : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var psuId = RuleSupport.Id(build, SlotKind.Psu);
        var cpuId = RuleSupport.Id(build, SlotKind.Cpu);
        var gpuId = RuleSupport.Id(build, SlotKind.Gpu);
        if (string.IsNullOrWhiteSpace(psuId) || string.IsNullOrWhiteSpace(cpuId) || string.IsNullOrWhiteSpace(gpuId))
            return RuleSupport.Waiting("R9", SlotKind.Psu, SlotKind.Gpu, "Waiting for a PSU, CPU, and GPU to estimate power headroom.");

        if (catalog.Find(psuId) is not PsuPart psu)
            return RuleSupport.Missing("R9", SlotKind.Psu, SlotKind.Gpu, "power supply");
        if (catalog.Find(cpuId) is not CpuPart || catalog.Find(gpuId) is not GpuPart)
            return RuleSupport.Result("R9", RuleStatus.Error, "CPU or GPU is no longer in the catalog, so PSU fit cannot be checked.", SlotKind.Psu, SlotKind.Gpu);
        if (psu.Wattage is null)
            return RuleSupport.UnknownSpec("R9", SlotKind.Psu, SlotKind.Gpu, "PSU wattage");
        var estimate = powerEstimator.Estimate(build, catalog);
        if (estimate is null)
            return RuleSupport.UnknownSpec("R9", SlotKind.Psu, SlotKind.Gpu, "CPU/GPU power draw");

        if (psu.Wattage < estimate.LoadW)
            return RuleSupport.Result("R9", RuleStatus.Error, $"{psu.Wattage} W PSU is below the estimated {estimate.LoadW} W load.", SlotKind.Psu, SlotKind.Gpu);
        if (estimate.RecommendedPsuW is int recommended && psu.Wattage < recommended)
            return RuleSupport.Result("R9", RuleStatus.Note, $"{psu.Wattage} W PSU covers the estimated {estimate.LoadW} W load but is below the {recommended} W recommendation.", SlotKind.Psu, SlotKind.Gpu);
        if (estimate.RecommendedPsuW is null)
            return RuleSupport.Result("R9", RuleStatus.Note, $"{psu.Wattage} W PSU covers the estimated {estimate.LoadW} W load, but no standard PSU size provides the full 30% headroom.", SlotKind.Psu, SlotKind.Gpu);
        return RuleSupport.Result("R9", RuleStatus.Pass, $"{psu.Wattage} W PSU covers the estimated {estimate.LoadW} W load with recommended headroom.", SlotKind.Psu, SlotKind.Gpu);
    }
}

public sealed class GpuPowerConnectorRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var result = RuleSupport.ValidatePair<PsuPart, GpuPart>(build, catalog, "R10", SlotKind.Psu, SlotKind.Gpu, "PSU", "GPU", out var psu, out var gpu);
        if (result is not null) return result;
        var selectedPsu = psu!;
        var connector = gpu!.PowerConnector?.Trim() ?? string.Empty;
        if (connector.Equals("none", StringComparison.OrdinalIgnoreCase))
            return RuleSupport.Result("R10", RuleStatus.Pass, "GPU does not require a dedicated PSU power connector.", SlotKind.Psu, SlotKind.Gpu);
        if (string.IsNullOrWhiteSpace(connector))
            return RuleSupport.UnknownSpec("R10", SlotKind.Psu, SlotKind.Gpu, "GPU connector or PSU connector count");

        if (connector.Contains("12V-2x6", StringComparison.OrdinalIgnoreCase) ||
            connector.Contains("12VHPWR", StringComparison.OrdinalIgnoreCase))
        {
            if (selectedPsu.Has12v2x6 is null)
                return RuleSupport.UnknownSpec("R10", SlotKind.Psu, SlotKind.Gpu, "PSU 12V-2x6 support");
            var hasConnector = selectedPsu.Has12v2x6.Value;
            return RuleSupport.Result("R10", hasConnector ? RuleStatus.Pass : RuleStatus.Error,
                hasConnector ? "PSU provides a 12V-2x6 connector for the GPU." : "GPU requires 12V-2x6, which this PSU does not list.",
                SlotKind.Psu, SlotKind.Gpu);
        }

        if (selectedPsu.Pcie8PinCount is null)
            return RuleSupport.UnknownSpec("R10", SlotKind.Psu, SlotKind.Gpu, "PSU 8-pin connector count");

        if (!RuleSupport.TryConnectorCount(connector, out var requiredCount))
            return RuleSupport.UnknownSpec("R10", SlotKind.Psu, SlotKind.Gpu, "GPU power connector format");
        var enough = selectedPsu.Pcie8PinCount >= requiredCount;
        return RuleSupport.Result("R10", enough ? RuleStatus.Pass : RuleStatus.Error,
            enough ? $"PSU provides enough 8-pin connectors for the GPU ({requiredCount} required)." : $"GPU needs {requiredCount} 8-pin connector(s), but PSU lists {selectedPsu.Pcie8PinCount}.",
            SlotKind.Psu, SlotKind.Gpu);
    }
}

public sealed class IntegratedGraphicsRule : ICompatibilityRule
{
    public RuleResult Evaluate(Build build, PartCatalog catalog)
    {
        var cpuId = RuleSupport.Id(build, SlotKind.Cpu);
        if (string.IsNullOrWhiteSpace(cpuId))
            return RuleSupport.Waiting("R11", SlotKind.Cpu, SlotKind.Gpu, "Waiting for a CPU.");
        if (catalog.Find(cpuId) is not CpuPart cpu)
            return RuleSupport.Missing("R11", SlotKind.Cpu, SlotKind.Gpu, "CPU");
        if (cpu.HasIgpu is null)
            return RuleSupport.UnknownSpec("R11", SlotKind.Cpu, SlotKind.Gpu, "CPU integrated graphics support");
        if (cpu.HasIgpu.Value)
            return RuleSupport.Result("R11", RuleStatus.Pass, "CPU has integrated graphics; a dedicated GPU is optional.", SlotKind.Cpu, SlotKind.Gpu);
        if (string.IsNullOrWhiteSpace(RuleSupport.Id(build, SlotKind.Gpu)))
            return RuleSupport.Result("R11", RuleStatus.Note, "This CPU has no integrated graphics; add a GPU for display output.", SlotKind.Cpu, SlotKind.Gpu);
        if (catalog.Find(RuleSupport.Id(build, SlotKind.Gpu)!) is not GpuPart)
            return RuleSupport.Result("R11", RuleStatus.Error, "Selected GPU is no longer in the catalog.", SlotKind.Cpu, SlotKind.Gpu);
        return RuleSupport.Result("R11", RuleStatus.Pass, "A dedicated GPU is selected for this CPU.", SlotKind.Cpu, SlotKind.Gpu);
    }
}
