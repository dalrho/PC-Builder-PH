using System.Globalization;
using CsvHelper;
using PcBuilder.Core.Models;
using PcBuilder.Data.Csv;

namespace PcBuilder.Data.Catalog;

public sealed class CatalogLoader
{
    private static readonly string[] CommonPartColumns =
    ["id", "brand", "name", "image_file", "image_source_url", "spec_source_url"];

    public CatalogLoadReport Load(string dataDirectory)
    {
        var issues = new List<CatalogValidationIssue>();
        var parts = new List<Part>();
        parts.AddRange(Read<CpuCsvRow>(dataDirectory, "cpu.csv", [.. CommonPartColumns, "socket", "cores", "threads", "base_ghz", "boost_ghz", "tdp_w", "max_power_w", "has_igpu", "perf_score"], issues).Select(row => new CpuPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Socket = row.Socket, Cores = row.Cores, Threads = row.Threads, BaseGhz = row.BaseGhz,
            BoostGhz = row.BoostGhz, TdpW = row.TdpW, MaxPowerW = row.MaxPowerW,
            HasIgpu = row.HasIgpu, PerfScore = row.PerfScore
        }));
        parts.AddRange(Read<MotherboardCsvRow>(dataDirectory, "motherboard.csv", [.. CommonPartColumns, "chipset", "socket", "form_factor", "ram_type", "ram_slots", "max_ram_gb", "m2_slots", "sata_ports", "has_wifi"], issues).Select(row => new MotherboardPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Chipset = row.Chipset, Socket = row.Socket, FormFactor = row.FormFactor, RamType = row.RamType,
            RamSlots = row.RamSlots, MaxRamGb = row.MaxRamGb, M2Slots = row.M2Slots,
            SataPorts = row.SataPorts, HasWifi = row.HasWifi
        }));
        parts.AddRange(Read<MemoryCsvRow>(dataDirectory, "memory.csv", [.. CommonPartColumns, "ram_type", "speed_mhz", "kit_capacity_gb", "modules"], issues).Select(row => new MemoryPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            RamType = row.RamType, SpeedMhz = row.SpeedMhz, KitCapacityGb = row.KitCapacityGb, Modules = row.Modules
        }));
        parts.AddRange(Read<GpuCsvRow>(dataDirectory, "gpu.csv", [.. CommonPartColumns, "chipset", "vram_gb", "length_mm", "tdp_w", "power_connector", "recommended_psu_w", "perf_score"], issues).Select(row => new GpuPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Chipset = row.Chipset, VramGb = row.VramGb, LengthMm = row.LengthMm, TdpW = row.TdpW,
            PowerConnector = row.PowerConnector, RecommendedPsuW = row.RecommendedPsuW, PerfScore = row.PerfScore
        }));
        parts.AddRange(Read<StorageCsvRow>(dataDirectory, "storage.csv", [.. CommonPartColumns, "kind", "interface", "capacity_gb", "form_factor"], issues).Select(row => new StoragePart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Kind = row.Kind, Interface = row.Interface, CapacityGb = row.CapacityGb, FormFactor = row.FormFactor
        }));
        parts.AddRange(Read<PsuCsvRow>(dataDirectory, "psu.csv", [.. CommonPartColumns, "wattage", "efficiency", "modular", "pcie_8pin_count", "has_12v_2x6"], issues).Select(row => new PsuPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Wattage = row.Wattage, Efficiency = row.Efficiency, Modular = row.Modular,
            Pcie8PinCount = row.Pcie8PinCount, Has12v2x6 = row.Has12v2x6
        }));
        parts.AddRange(Read<CaseCsvRow>(dataDirectory, "case.csv", [.. CommonPartColumns, "supported_forms", "max_gpu_mm", "max_cooler_mm", "radiator_support", "color"], issues).Select(row => new CasePart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            SupportedForms = ParseList(row.SupportedForms), MaxGpuMm = row.MaxGpuMm,
            MaxCoolerMm = row.MaxCoolerMm, RadiatorSupport = ParseList(row.RadiatorSupport), Color = row.Color
        }));
        parts.AddRange(Read<CoolerCsvRow>(dataDirectory, "cooler.csv", [.. CommonPartColumns, "kind", "sockets", "height_mm", "radiator_mm", "rated_tdp_w"], issues).Select(row => new CoolerPart
        {
            Id = row.Id, Brand = row.Brand, Name = row.Name, ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl, SpecSourceUrl = row.SpecSourceUrl,
            Kind = row.Kind, Sockets = ParseList(row.Sockets), HeightMm = row.HeightMm,
            RadiatorMm = row.RadiatorMm, RatedTdpW = row.RatedTdpW
        }));

        var prices = Read<PriceCsvRow>(dataDirectory, "prices.csv", ["part_id", "store", "price_php", "url", "in_stock", "updated"], issues)
            .Select(row => new PriceOffer(row.PartId, row.Store, row.PricePhp, row.Url, row.InStock, row.Updated)).ToArray();
        var stores = Read<StoreCsvRow>(dataDirectory, "stores.csv", ["store", "website", "logo_file", "notes"], issues)
            .Select(row => new Store(row.Name, row.Website, row.LogoFile, row.Notes)).ToArray();

        return new CatalogLoadReport(new CatalogData(parts, prices, stores), issues);
    }

    private static IReadOnlyList<T> Read<T>(
        string dataDirectory,
        string fileName,
        IReadOnlyCollection<string> requiredColumns,
        ICollection<CatalogValidationIssue> issues)
        where T : class
    {
        var filePath = Path.Combine(dataDirectory, fileName);
        if (!File.Exists(filePath))
        {
            issues.Add(new CatalogValidationIssue(CatalogIssueSeverity.Error, "MISSING_FILE", $"Required CSV file '{fileName}' was not found.", fileName));
            return [];
        }

        try
        {
            using var csv = CsvReader.FromFile(filePath, new CsvReaderOptions
            {
                FormatProvider = CultureInfo.InvariantCulture,
                NormalizeHeaderName = header => header.Trim().ToLowerInvariant(),
                MalformedData = CsvMalformedDataHandling.Throw,
                FieldCountMismatch = CsvFieldCountHandling.Throw,
                TrackLineNumbers = true,
                IncludeValuesInExceptions = false
            });

            csv.ReadHeader();
            var headers = csv.Headers.Select(header => header.Trim().ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missingColumns = requiredColumns.Where(column => !headers.Contains(column)).ToArray();
            foreach (var column in missingColumns)
            {
                issues.Add(new CatalogValidationIssue(CatalogIssueSeverity.Error, "MISSING_COLUMN", $"Required column '{column}' is missing from '{fileName}'.", fileName));
            }

            if (missingColumns.Length > 0)
            {
                return [];
            }

            return csv.GetRecords<T>().ToArray();
        }
        catch (Exception exception) when (exception is CsvFormatException or FormatException or KeyNotFoundException or InvalidOperationException)
        {
            issues.Add(new CatalogValidationIssue(
                CatalogIssueSeverity.Error,
                "INVALID_CSV_VALUE",
                $"Could not parse '{fileName}': {exception.Message}",
                fileName,
                null));
            return [];
        }
        catch (IOException exception)
        {
            issues.Add(new CatalogValidationIssue(CatalogIssueSeverity.Error, "READ_ERROR", $"Could not read '{fileName}': {exception.Message}", fileName));
            return [];
        }
    }

    private static List<string> ParseList(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
}
