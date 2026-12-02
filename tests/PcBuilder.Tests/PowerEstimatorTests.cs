using PcBuilder.Core.Compatibility;
using PcBuilder.Core.Models;

namespace PcBuilder.Tests;

public sealed class PowerEstimatorTests
{
    [Fact]
    public void UsesMaxCpuPowerAndGpuTdpThenRoundsUpWithThirtyPercentHeadroom()
    {
        var estimate = new PowerEstimator().Estimate(Build("cpu", "gpu"), new PartCatalog(
        [
            new CpuPart { Id = "cpu", TdpW = 65, MaxPowerW = 100 },
            new GpuPart { Id = "gpu", TdpW = 200 }
        ]));

        Assert.Equal(new PowerEstimate(380, 500), estimate);
    }

    [Fact]
    public void FallsBackToCpuTdpWhenMaxPowerIsMissing()
    {
        var estimate = new PowerEstimator().Estimate(Build("cpu", "gpu"), new PartCatalog(
        [
            new CpuPart { Id = "cpu", TdpW = 65 },
            new GpuPart { Id = "gpu", TdpW = 100 }
        ]));

        Assert.Equal(new PowerEstimate(245, 450), estimate);
    }

    [Fact]
    public void ReturnsNoRecommendationWhenLoadExceedsLargestStandardPsu()
    {
        var estimate = new PowerEstimator().Estimate(Build("cpu", "gpu"), new PartCatalog(
        [
            new CpuPart { Id = "cpu", MaxPowerW = 800 },
            new GpuPart { Id = "gpu", TdpW = 200 }
        ]));

        Assert.Equal(new PowerEstimate(1080, null), estimate);
    }

    [Fact]
    public void ReturnsNullWhenARequiredPartOrPowerValueIsUnavailable()
    {
        var estimator = new PowerEstimator();
        var catalog = new PartCatalog([new CpuPart { Id = "cpu", TdpW = 65 }, new GpuPart { Id = "gpu" }]);

        Assert.Null(estimator.Estimate(new Build(new Dictionary<SlotKind, string?>()), catalog));
        Assert.Null(estimator.Estimate(Build("cpu", "gpu"), catalog));
    }

    private static Build Build(string cpuId, string gpuId) => new(new Dictionary<SlotKind, string?>
    {
        [SlotKind.Cpu] = cpuId,
        [SlotKind.Gpu] = gpuId
    });
}
