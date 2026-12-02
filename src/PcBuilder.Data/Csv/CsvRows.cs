using CsvHelper;

namespace PcBuilder.Data.Csv;

public abstract partial class PartCsvRow
{
    [CsvColumn("id")]
    public string Id { get; set; } = string.Empty;

    [CsvColumn("brand")]
    public string Brand { get; set; } = string.Empty;

    [CsvColumn("name")]
    public string Name { get; set; } = string.Empty;

    [CsvColumn("image_file")]
    public string ImageFile { get; set; } = string.Empty;

    [CsvColumn("image_source_url")]
    public string ImageSourceUrl { get; set; } = string.Empty;

    [CsvColumn("spec_source_url")]
    public string SpecSourceUrl { get; set; } = string.Empty;
}

[CsvRecord]
public partial class CpuCsvRow : PartCsvRow
{
    [CsvColumn("socket")] public string Socket { get; set; } = string.Empty;
    [CsvColumn("cores")] public int? Cores { get; set; }
    [CsvColumn("threads")] public int? Threads { get; set; }
    [CsvColumn("base_ghz")] public decimal? BaseGhz { get; set; }
    [CsvColumn("boost_ghz")] public decimal? BoostGhz { get; set; }
    [CsvColumn("tdp_w")] public int? TdpW { get; set; }
    [CsvColumn("max_power_w")] public int? MaxPowerW { get; set; }
    [CsvColumn("has_igpu")] public bool? HasIgpu { get; set; }
    [CsvColumn("perf_score")] public decimal? PerfScore { get; set; }
}

[CsvRecord]
public partial class MotherboardCsvRow : PartCsvRow
{
    [CsvColumn("chipset")] public string Chipset { get; set; } = string.Empty;
    [CsvColumn("socket")] public string Socket { get; set; } = string.Empty;
    [CsvColumn("form_factor")] public string FormFactor { get; set; } = string.Empty;
    [CsvColumn("ram_type")] public string RamType { get; set; } = string.Empty;
    [CsvColumn("ram_slots")] public int? RamSlots { get; set; }
    [CsvColumn("max_ram_gb")] public int? MaxRamGb { get; set; }
    [CsvColumn("m2_slots")] public int? M2Slots { get; set; }
    [CsvColumn("sata_ports")] public int? SataPorts { get; set; }
    [CsvColumn("has_wifi")] public bool? HasWifi { get; set; }
}

[CsvRecord]
public partial class MemoryCsvRow : PartCsvRow
{
    [CsvColumn("ram_type")] public string RamType { get; set; } = string.Empty;
    [CsvColumn("speed_mhz")] public int? SpeedMhz { get; set; }
    [CsvColumn("kit_capacity_gb")] public int? KitCapacityGb { get; set; }
    [CsvColumn("modules")] public int? Modules { get; set; }
}

[CsvRecord]
public partial class GpuCsvRow : PartCsvRow
{
    [CsvColumn("chipset")] public string Chipset { get; set; } = string.Empty;
    [CsvColumn("vram_gb")] public int? VramGb { get; set; }
    [CsvColumn("length_mm")] public int? LengthMm { get; set; }
    [CsvColumn("tdp_w")] public int? TdpW { get; set; }
    [CsvColumn("power_connector")] public string PowerConnector { get; set; } = string.Empty;
    [CsvColumn("recommended_psu_w")] public int? RecommendedPsuW { get; set; }
    [CsvColumn("perf_score")] public decimal? PerfScore { get; set; }
}

[CsvRecord]
public partial class StorageCsvRow : PartCsvRow
{
    [CsvColumn("kind")] public string Kind { get; set; } = string.Empty;
    [CsvColumn("interface")] public string Interface { get; set; } = string.Empty;
    [CsvColumn("capacity_gb")] public int? CapacityGb { get; set; }
    [CsvColumn("form_factor")] public string FormFactor { get; set; } = string.Empty;
}

[CsvRecord]
public partial class PsuCsvRow : PartCsvRow
{
    [CsvColumn("wattage")] public int? Wattage { get; set; }
    [CsvColumn("efficiency")] public string Efficiency { get; set; } = string.Empty;
    [CsvColumn("modular")] public bool? Modular { get; set; }
    [CsvColumn("pcie_8pin_count")] public int? Pcie8PinCount { get; set; }
    [CsvColumn("has_12v_2x6")] public bool? Has12v2x6 { get; set; }
}

[CsvRecord]
public partial class CaseCsvRow : PartCsvRow
{
    [CsvColumn("supported_forms")] public string SupportedForms { get; set; } = string.Empty;
    [CsvColumn("max_gpu_mm")] public int? MaxGpuMm { get; set; }
    [CsvColumn("max_cooler_mm")] public int? MaxCoolerMm { get; set; }
    [CsvColumn("radiator_support")] public string RadiatorSupport { get; set; } = string.Empty;
    [CsvColumn("color")] public string Color { get; set; } = string.Empty;
}

[CsvRecord]
public partial class CoolerCsvRow : PartCsvRow
{
    [CsvColumn("kind")] public string Kind { get; set; } = string.Empty;
    [CsvColumn("sockets")] public string Sockets { get; set; } = string.Empty;
    [CsvColumn("height_mm")] public int? HeightMm { get; set; }
    [CsvColumn("radiator_mm")] public int? RadiatorMm { get; set; }
    [CsvColumn("rated_tdp_w")] public int? RatedTdpW { get; set; }
}

[CsvRecord]
public partial class PriceCsvRow
{
    [CsvColumn("part_id")] public string PartId { get; set; } = string.Empty;
    [CsvColumn("store")] public string Store { get; set; } = string.Empty;
    [CsvColumn("price_php")] public decimal PricePhp { get; set; }
    [CsvColumn("url")] public string Url { get; set; } = string.Empty;
    [CsvColumn("in_stock")] public bool InStock { get; set; }
    [CsvColumn("updated")] public DateOnly Updated { get; set; }
}

[CsvRecord]
public partial class StoreCsvRow
{
    [CsvColumn("store")] public string Name { get; set; } = string.Empty;
    [CsvColumn("website")] public string Website { get; set; } = string.Empty;
    [CsvColumn("logo_file")] public string LogoFile { get; set; } = string.Empty;
    [CsvColumn("notes")] public string Notes { get; set; } = string.Empty;
}
