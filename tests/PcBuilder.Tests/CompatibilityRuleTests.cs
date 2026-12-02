using PcBuilder.Core.Compatibility;
using PcBuilder.Core.Models;

namespace PcBuilder.Tests;

public sealed class CompatibilityRuleTests
{
    private readonly PartCatalog _catalog = new PartCatalog(
    [
        new CpuPart { Id = "cpu", Socket = "AM5", TdpW = 65, MaxPowerW = 100, HasIgpu = false },
        new CpuPart { Id = "cpu-other-socket", Socket = "LGA1700", TdpW = 65, MaxPowerW = 100, HasIgpu = true },
        new MotherboardPart { Id = "board", Socket = "AM5", FormFactor = "ATX", RamType = "DDR5", RamSlots = 4, MaxRamGb = 128, M2Slots = 2, SataPorts = 4 },
        new MemoryPart { Id = "memory", RamType = "DDR5", KitCapacityGb = 32, Modules = 2 },
        new MemoryPart { Id = "memory-other-type", RamType = "DDR4", KitCapacityGb = 32, Modules = 2 },
        new GpuPart { Id = "gpu", LengthMm = 240, TdpW = 200, PowerConnector = "1x8pin" },
        new GpuPart { Id = "gpu-12v", LengthMm = 240, TdpW = 200, PowerConnector = "12V-2x6" },
        new CasePart { Id = "case", SupportedForms = ["ATX", "mATX"], MaxGpuMm = 260, MaxCoolerMm = 150, RadiatorSupport = ["240"] },
        new CasePart { Id = "case-small", SupportedForms = ["ITX"], MaxGpuMm = 220, MaxCoolerMm = 100, RadiatorSupport = ["120"] },
        new CoolerPart { Id = "cooler", Kind = "Air", Sockets = ["AM5"], HeightMm = 120 },
        new CoolerPart { Id = "cooler-other-socket", Kind = "Air", Sockets = ["LGA1700"], HeightMm = 120 },
        new CoolerPart { Id = "aio", Kind = "AIO", Sockets = ["AM5"], RadiatorMm = 240 },
        new StoragePart { Id = "storage", Kind = "NVMe", Interface = "PCIe 4.0 NVMe", FormFactor = "M.2" },
        new StoragePart { Id = "sata-storage", Kind = "SATA SSD", Interface = "SATA", FormFactor = "2.5 inch" },
        new PsuPart { Id = "psu", Wattage = 650, Pcie8PinCount = 2, Has12v2x6 = true },
        new PsuPart { Id = "small-psu", Wattage = 350, Pcie8PinCount = 0, Has12v2x6 = false },
        new PsuPart { Id = "mid-psu", Wattage = 450, Pcie8PinCount = 1, Has12v2x6 = false }
    ]);

    [Fact]
    public void R1ChecksCpuSocket()
    {
        AssertStatus(new CpuSocketRule(), RuleStatus.Pass, (SlotKind.Cpu, "cpu"), (SlotKind.Motherboard, "board"));
        AssertStatus(new CpuSocketRule(), RuleStatus.Error, (SlotKind.Cpu, "cpu-other-socket"), (SlotKind.Motherboard, "board"));
    }

    [Fact]
    public void R2ChecksMemoryType()
    {
        AssertStatus(new MemoryTypeRule(), RuleStatus.Pass, (SlotKind.Memory, "memory"), (SlotKind.Motherboard, "board"));
        AssertStatus(new MemoryTypeRule(), RuleStatus.Error, (SlotKind.Memory, "memory-other-type"), (SlotKind.Motherboard, "board"));
    }

    [Fact]
    public void R3ChecksMemoryCapacityAndSlotCount()
    {
        AssertStatus(new MemoryCapacityRule(), RuleStatus.Pass, (SlotKind.Memory, "memory"), (SlotKind.Motherboard, "board"));
        var smallBoard = new MotherboardPart { Id = "small-board", RamType = "DDR5", RamSlots = 1, MaxRamGb = 16 };
        var catalog = new PartCatalog(_catalog.All.Append(smallBoard));
        AssertStatus(new MemoryCapacityRule(), RuleStatus.Error, catalog, (SlotKind.Memory, "memory"), (SlotKind.Motherboard, "small-board"));
    }

    [Fact]
    public void R4ChecksMotherboardFormFactorAgainstCase()
    {
        AssertStatus(new MotherboardFormFactorRule(), RuleStatus.Pass, (SlotKind.Motherboard, "board"), (SlotKind.Case, "case"));
        AssertStatus(new MotherboardFormFactorRule(), RuleStatus.Error, (SlotKind.Motherboard, "board"), (SlotKind.Case, "case-small"));
    }

    [Fact]
    public void R5ChecksGpuClearance()
    {
        AssertStatus(new GpuClearanceRule(), RuleStatus.Pass, (SlotKind.Gpu, "gpu"), (SlotKind.Case, "case"));
        AssertStatus(new GpuClearanceRule(), RuleStatus.Note, new PartCatalog(_catalog.All.Append(new CasePart { Id = "case-near-fit", MaxGpuMm = 235 })), (SlotKind.Gpu, "gpu"), (SlotKind.Case, "case-near-fit"));
        AssertStatus(new GpuClearanceRule(), RuleStatus.Error, (SlotKind.Gpu, "gpu"), (SlotKind.Case, "case-small"));
    }

    [Fact]
    public void R6ChecksAirCoolerAndRadiatorClearance()
    {
        AssertStatus(new CoolerClearanceRule(), RuleStatus.Pass, (SlotKind.Cooler, "cooler"), (SlotKind.Case, "case"));
        AssertStatus(new CoolerClearanceRule(), RuleStatus.Error, (SlotKind.Cooler, "cooler"), (SlotKind.Case, "case-small"));
        AssertStatus(new CoolerClearanceRule(), RuleStatus.Pass, (SlotKind.Cooler, "aio"), (SlotKind.Case, "case"));
    }

    [Fact]
    public void R7ChecksCoolerSocketSupport()
    {
        AssertStatus(new CoolerSocketRule(), RuleStatus.Pass, (SlotKind.Cooler, "cooler"), (SlotKind.Cpu, "cpu"));
        AssertStatus(new CoolerSocketRule(), RuleStatus.Error, (SlotKind.Cooler, "cooler-other-socket"), (SlotKind.Cpu, "cpu"));
    }

    [Fact]
    public void R8ChecksNvmeAndSataConnections()
    {
        AssertStatus(new StorageCompatibilityRule(), RuleStatus.Pass, (SlotKind.Storage, "storage"), (SlotKind.Motherboard, "board"));
        AssertStatus(new StorageCompatibilityRule(), RuleStatus.Error, new PartCatalog(_catalog.All.Append(new MotherboardPart { Id = "no-m2-board", M2Slots = 0 })), (SlotKind.Storage, "storage"), (SlotKind.Motherboard, "no-m2-board"));
        AssertStatus(new StorageCompatibilityRule(), RuleStatus.Pass, (SlotKind.Storage, "sata-storage"), (SlotKind.Motherboard, "board"));
    }

    [Fact]
    public void R9ChecksPsuWattageAndHeadroom()
    {
        var rule = new PsuCapacityRule(new PowerEstimator());
        AssertStatus(rule, RuleStatus.Pass, (SlotKind.Psu, "psu"), (SlotKind.Cpu, "cpu"), (SlotKind.Gpu, "gpu"));
        AssertStatus(rule, RuleStatus.Error, (SlotKind.Psu, "small-psu"), (SlotKind.Cpu, "cpu"), (SlotKind.Gpu, "gpu"));
        AssertStatus(rule, RuleStatus.Note, (SlotKind.Psu, "mid-psu"), (SlotKind.Cpu, "cpu"), (SlotKind.Gpu, "gpu"));
    }

    [Fact]
    public void R10ChecksGpuPowerConnectors()
    {
        AssertStatus(new GpuPowerConnectorRule(), RuleStatus.Pass, (SlotKind.Psu, "psu"), (SlotKind.Gpu, "gpu"));
        AssertStatus(new GpuPowerConnectorRule(), RuleStatus.Error, (SlotKind.Psu, "small-psu"), (SlotKind.Gpu, "gpu"));
        AssertStatus(new GpuPowerConnectorRule(), RuleStatus.Pass, (SlotKind.Psu, "psu"), (SlotKind.Gpu, "gpu-12v"));
        var integratedGpu = new GpuPart { Id = "integrated-gpu", PowerConnector = "none" };
        AssertStatus(new GpuPowerConnectorRule(), RuleStatus.Pass, new PartCatalog(_catalog.All.Append(integratedGpu)), (SlotKind.Psu, "psu"), (SlotKind.Gpu, "integrated-gpu"));
    }

    [Fact]
    public void R11ExplainsWhenDedicatedGpuIsNeeded()
    {
        var rule = new IntegratedGraphicsRule();
        AssertStatus(rule, RuleStatus.Pass, (SlotKind.Cpu, "cpu-other-socket"));
        AssertStatus(rule, RuleStatus.Pass, (SlotKind.Cpu, "cpu"), (SlotKind.Gpu, "gpu"));
        AssertStatus(rule, RuleStatus.Note, (SlotKind.Cpu, "cpu"));
        AssertStatus(rule, RuleStatus.Error, (SlotKind.Cpu, "cpu"), (SlotKind.Gpu, "removed-gpu"));
    }

    [Fact]
    public void AllRulesWaitUntilTheirRequiredPartsAreSelected()
    {
        ICompatibilityRule[] rules =
        [
            new CpuSocketRule(), new MemoryTypeRule(), new MemoryCapacityRule(), new MotherboardFormFactorRule(),
            new GpuClearanceRule(), new CoolerClearanceRule(), new CoolerSocketRule(), new StorageCompatibilityRule(),
            new PsuCapacityRule(new PowerEstimator()), new GpuPowerConnectorRule(), new IntegratedGraphicsRule()
        ];

        var results = new CompatibilityEngine(rules).Evaluate(new Build(new Dictionary<SlotKind, string?>()), _catalog);

        Assert.Equal(11, results.Count);
        Assert.All(results, result => Assert.Equal(RuleStatus.Waiting, result.Status));
    }

    private void AssertStatus(ICompatibilityRule rule, RuleStatus expected, params (SlotKind Slot, string? Id)[] selections) =>
        AssertStatus(rule, expected, _catalog, selections);

    private static void AssertStatus(ICompatibilityRule rule, RuleStatus expected, PartCatalog catalog, params (SlotKind Slot, string? Id)[] selections)
    {
        var build = new Build(selections.ToDictionary(selection => selection.Slot, selection => selection.Id));
        Assert.Equal(expected, rule.Evaluate(build, catalog).Status);
    }
}
