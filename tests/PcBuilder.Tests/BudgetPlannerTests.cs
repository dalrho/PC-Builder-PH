using PcBuilder.Core.Budget;
using PcBuilder.Core.Compatibility;
using PcBuilder.Core.Models;
using PcBuilder.Core.Performance;
using PcBuilder.Data.Catalog;

namespace PcBuilder.Tests;

public sealed class BudgetPlannerTests
{
    [Fact]
    public void Plan_ReturnsCompatibleBuildWithinBudget()
    {
        var (planner, data, allocations) = CreatePlanner();

        var result = planner.Plan(100000m, PerformanceUseCase.Gaming, allocations, data.Parts, data.PriceOffers);

        Assert.True(result.IsComplete);
        Assert.False(result.IsOverBudget);
        Assert.Equal(8, result.Items.Count);
        Assert.DoesNotContain(result.Compatibility, check => check.Status == RuleStatus.Error);
    }

    [Fact]
    public void Plan_ReturnsCheapestCompatibleBuildWhenBudgetIsTooLow()
    {
        var (planner, data, allocations) = CreatePlanner();

        var result = planner.Plan(10000m, PerformanceUseCase.Gaming, allocations, data.Parts, data.PriceOffers);

        Assert.True(result.IsComplete);
        Assert.True(result.IsOverBudget);
        Assert.Contains("over budget", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(result.Compatibility, check => check.Status == RuleStatus.Error);
    }

    private static (BudgetPlanner Planner, CatalogData Data, IReadOnlyDictionary<SlotKind, decimal> Allocations) CreatePlanner()
    {
        var power = new PowerEstimator();
        var engine = new CompatibilityEngine(
        [
            new CpuSocketRule(), new MemoryTypeRule(), new MemoryCapacityRule(),
            new MotherboardFormFactorRule(), new GpuClearanceRule(), new CoolerClearanceRule(),
            new CoolerSocketRule(), new StorageCompatibilityRule(), new PsuCapacityRule(power),
            new GpuPowerConnectorRule(), new IntegratedGraphicsRule()
        ]);
        var parts = new Part[]
        {
            new CpuPart { Id = "test-cpu", Brand = "Test", Name = "CPU", Socket = "AM5", TdpW = 65, HasIgpu = true, PerfScore = 80 },
            new MotherboardPart { Id = "test-board", Brand = "Test", Name = "Board", Socket = "AM5", FormFactor = "mATX", RamType = "DDR5", RamSlots = 2, MaxRamGb = 64, M2Slots = 1, SataPorts = 4 },
            new MemoryPart { Id = "test-memory", Brand = "Test", Name = "Memory", RamType = "DDR5", KitCapacityGb = 32, Modules = 2, SpeedMhz = 6000 },
            new GpuPart { Id = "test-gpu", Brand = "Test", Name = "GPU", TdpW = 100, LengthMm = 200, PowerConnector = "1x8pin", RecommendedPsuW = 450, PerfScore = 80 },
            new StoragePart { Id = "test-storage", Brand = "Test", Name = "Storage", Kind = "NVMe", Interface = "PCIe 4.0 x4", CapacityGb = 1000, FormFactor = "M.2 2280" },
            new PsuPart { Id = "test-psu", Brand = "Test", Name = "PSU", Wattage = 550, Efficiency = "80 Plus Bronze", Pcie8PinCount = 1, Has12v2x6 = false },
            new CasePart { Id = "test-case", Brand = "Test", Name = "Case", SupportedForms = ["mATX", "ITX"], MaxGpuMm = 300, MaxCoolerMm = 160, RadiatorSupport = ["120", "240"] },
            new CoolerPart { Id = "test-cooler", Brand = "Test", Name = "Cooler", Kind = "Air", Sockets = ["AM5"], HeightMm = 150 }
        };
        var prices = parts.Select((part, index) => new PriceOffer(part.Id, "Test Store", 5000m + index * 1000m, "https://example.com/" + part.Id, false, new DateOnly(2026, 12, 2))).ToArray();
        var data = new CatalogData(parts, prices, [new Store("Test Store", "https://example.com", "", "")]);
        IReadOnlyDictionary<SlotKind, decimal> allocations = Enum.GetValues<SlotKind>().ToDictionary(slot => slot, _ => 0.125m);
        return (new BudgetPlanner(engine), data, allocations);
    }
}
