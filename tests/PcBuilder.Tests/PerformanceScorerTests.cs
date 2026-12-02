using PcBuilder.Core.Models;
using PcBuilder.Core.Performance;

namespace PcBuilder.Tests;

public sealed class PerformanceScorerTests
{
    [Theory]
    [InlineData(PerformanceUseCase.Gaming, 73)]
    [InlineData(PerformanceUseCase.VideoEditing, 75)]
    [InlineData(PerformanceUseCase.Office, 77)]
    public void AppliesUseCaseWeights(PerformanceUseCase useCase, decimal expectedScore)
    {
        var result = Score(useCase, cpuScore: 80, gpuScore: 70);

        Assert.Equal(expectedScore, result?.Score);
    }

    [Fact]
    public void AppliesLowMemoryAndHardDiskPenalties()
    {
        var lowMemory = Score(PerformanceUseCase.Gaming, cpuScore: 80, gpuScore: 70, memoryGb: 8);
        var exactlySixteenGb = Score(PerformanceUseCase.Gaming, cpuScore: 80, gpuScore: 70, memoryGb: 16);
        var hardDisk = Score(PerformanceUseCase.Gaming, cpuScore: 80, gpuScore: 70, storageKind: "HDD");

        Assert.Equal(63m, lowMemory?.Score);
        Assert.Equal(10, lowMemory?.MemoryPenalty);
        Assert.Equal(70m, exactlySixteenGb?.Score);
        Assert.Equal(3, exactlySixteenGb?.MemoryPenalty);
        Assert.Equal(65m, hardDisk?.Score);
        Assert.Equal(8, hardDisk?.StoragePenalty);
    }

    [Fact]
    public void ClampsPenalizedScoreAtZero()
    {
        var result = Score(PerformanceUseCase.Gaming, cpuScore: 5, gpuScore: 5, memoryGb: 8, storageKind: "HDD");

        Assert.Equal(0m, result?.Score);
    }

    [Fact]
    public void ReturnsNullWhenCpuOrGpuScoresAreUnavailable()
    {
        var build = Build("cpu", "gpu");
        var catalog = new PartCatalog([new CpuPart { Id = "cpu", PerfScore = 80 }, new GpuPart { Id = "gpu" }]);

        Assert.Null(new PerformanceScorer().Estimate(build, catalog, PerformanceUseCase.Gaming));
        Assert.Null(new PerformanceScorer().Estimate(new Build(new Dictionary<SlotKind, string?>()), catalog, PerformanceUseCase.Gaming));
    }

    private static PerformanceScore? Score(
        PerformanceUseCase useCase,
        decimal cpuScore,
        decimal gpuScore,
        int? memoryGb = null,
        string? storageKind = null)
    {
        var parts = new List<Part>
        {
            new CpuPart { Id = "cpu", PerfScore = cpuScore },
            new GpuPart { Id = "gpu", PerfScore = gpuScore }
        };
        var selections = new Dictionary<SlotKind, string?>
        {
            [SlotKind.Cpu] = "cpu",
            [SlotKind.Gpu] = "gpu"
        };
        if (memoryGb is int capacity)
        {
            parts.Add(new MemoryPart { Id = "memory", KitCapacityGb = capacity });
            selections[SlotKind.Memory] = "memory";
        }
        if (storageKind is not null)
        {
            parts.Add(new StoragePart { Id = "storage", Kind = storageKind });
            selections[SlotKind.Storage] = "storage";
        }

        return new PerformanceScorer().Estimate(new Build(selections), new PartCatalog(parts), useCase);
    }

    private static Build Build(string cpuId, string gpuId) => new(new Dictionary<SlotKind, string?>
    {
        [SlotKind.Cpu] = cpuId,
        [SlotKind.Gpu] = gpuId
    });
}

public sealed class BottleneckAnalyzerTests
{
    [Theory]
    [InlineData(70, 55, BottleneckLevel.Balanced)]
    [InlineData(80, 55, BottleneckLevel.Note)]
    [InlineData(80, 54, BottleneckLevel.Warning)]
    [InlineData(55, 80, BottleneckLevel.Note)]
    [InlineData(54, 80, BottleneckLevel.Warning)]
    public void UsesAbsoluteScoreGapThresholds(decimal cpuScore, decimal gpuScore, BottleneckLevel expectedLevel)
    {
        var catalog = new PartCatalog(
        [
            new CpuPart { Id = "cpu", PerfScore = cpuScore },
            new GpuPart { Id = "gpu", PerfScore = gpuScore }
        ]);

        var estimate = new BottleneckAnalyzer().Analyze(Build("cpu", "gpu"), catalog);

        Assert.Equal(expectedLevel, estimate?.Level);
        Assert.Contains("estimate", estimate!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WarningNamesTheWeakerComponent()
    {
        var catalog = new PartCatalog([new CpuPart { Id = "cpu", PerfScore = 80 }, new GpuPart { Id = "gpu", PerfScore = 50 }]);

        var estimate = new BottleneckAnalyzer().Analyze(Build("cpu", "gpu"), catalog);

        Assert.Equal(BottleneckLevel.Warning, estimate?.Level);
        Assert.Contains("GPU", estimate!.Message);
    }

    [Fact]
    public void RequiresBothBenchmarkScores()
    {
        var catalog = new PartCatalog([new CpuPart { Id = "cpu", PerfScore = 80 }, new GpuPart { Id = "gpu" }]);

        Assert.Null(new BottleneckAnalyzer().Analyze(Build("cpu", "gpu"), catalog));
    }

    private static Build Build(string cpuId, string gpuId) => new(new Dictionary<SlotKind, string?>
    {
        [SlotKind.Cpu] = cpuId,
        [SlotKind.Gpu] = gpuId
    });
}
