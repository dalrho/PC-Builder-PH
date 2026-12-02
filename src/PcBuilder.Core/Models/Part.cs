namespace PcBuilder.Core.Models;

public abstract record Part
{
    public string Id { get; init; } = string.Empty;
    public string Brand { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string ImageFile { get; init; } = string.Empty;
    public string ImageSourceUrl { get; init; } = string.Empty;
    public string SpecSourceUrl { get; init; } = string.Empty;
}

public sealed record CpuPart : Part
{
    public string Socket { get; init; } = string.Empty;
    public int? Cores { get; init; }
    public int? Threads { get; init; }
    public decimal? BaseGhz { get; init; }
    public decimal? BoostGhz { get; init; }
    public int? TdpW { get; init; }
    public int? MaxPowerW { get; init; }
    public bool? HasIgpu { get; init; }
    public decimal? PerfScore { get; init; }
}

public sealed record MotherboardPart : Part
{
    public string Chipset { get; init; } = string.Empty;
    public string Socket { get; init; } = string.Empty;
    public string FormFactor { get; init; } = string.Empty;
    public string RamType { get; init; } = string.Empty;
    public int? RamSlots { get; init; }
    public int? MaxRamGb { get; init; }
    public int? M2Slots { get; init; }
    public int? SataPorts { get; init; }
    public bool? HasWifi { get; init; }
}

public sealed record MemoryPart : Part
{
    public string RamType { get; init; } = string.Empty;
    public int? SpeedMhz { get; init; }
    public int? KitCapacityGb { get; init; }
    public int? Modules { get; init; }
}

public sealed record GpuPart : Part
{
    public string Chipset { get; init; } = string.Empty;
    public int? VramGb { get; init; }
    public int? LengthMm { get; init; }
    public int? TdpW { get; init; }
    public string PowerConnector { get; init; } = string.Empty;
    public int? RecommendedPsuW { get; init; }
    public decimal? PerfScore { get; init; }
}

public sealed record StoragePart : Part
{
    public string Kind { get; init; } = string.Empty;
    public string Interface { get; init; } = string.Empty;
    public int? CapacityGb { get; init; }
    public string FormFactor { get; init; } = string.Empty;
}

public sealed record PsuPart : Part
{
    public int? Wattage { get; init; }
    public string Efficiency { get; init; } = string.Empty;
    public bool? Modular { get; init; }
    public int? Pcie8PinCount { get; init; }
    public bool? Has12v2x6 { get; init; }
}

public sealed record CasePart : Part
{
    public List<string> SupportedForms { get; init; } = [];
    public int? MaxGpuMm { get; init; }
    public int? MaxCoolerMm { get; init; }
    public List<string> RadiatorSupport { get; init; } = [];
    public string Color { get; init; } = string.Empty;
}

public sealed record CoolerPart : Part
{
    public string Kind { get; init; } = string.Empty;
    public List<string> Sockets { get; init; } = [];
    public int? HeightMm { get; init; }
    public int? RadiatorMm { get; init; }
    public int? RatedTdpW { get; init; }
}
