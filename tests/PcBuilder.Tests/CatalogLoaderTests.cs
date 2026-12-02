using PcBuilder.Core.Models;
using PcBuilder.Data.Catalog;

namespace PcBuilder.Tests;

public sealed class CatalogLoaderTests
{
    private static readonly IReadOnlyDictionary<string, string> Headers = new Dictionary<string, string>
    {
        ["cpu.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,socket,cores,threads,base_ghz,boost_ghz,tdp_w,max_power_w,has_igpu,perf_score",
        ["motherboard.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,chipset,socket,form_factor,ram_type,ram_slots,max_ram_gb,m2_slots,sata_ports,has_wifi",
        ["memory.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,ram_type,speed_mhz,kit_capacity_gb,modules",
        ["gpu.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,chipset,vram_gb,length_mm,tdp_w,power_connector,recommended_psu_w,perf_score",
        ["storage.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,kind,interface,capacity_gb,form_factor",
        ["psu.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,wattage,efficiency,modular,pcie_8pin_count,has_12v_2x6",
        ["case.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,supported_forms,max_gpu_mm,max_cooler_mm,radiator_support,color",
        ["cooler.csv"] = "id,brand,name,image_file,image_source_url,spec_source_url,kind,sockets,height_mm,radiator_mm,rated_tdp_w",
        ["prices.csv"] = "part_id,store,price_php,url,in_stock,updated",
        ["stores.csv"] = "store,website,logo_file,notes"
    };

    [Fact]
    public void LoadsTypedRowsAndPipeSeparatedLists()
    {
        using var directory = new TemporaryDirectory();
        WriteEmptyCatalog(directory.Path);
        File.WriteAllText(Path.Combine(directory.Path, "cpu.csv"),
            Headers["cpu.csv"] + Environment.NewLine +
            "sample-cpu,Example,Example CPU,,https://example.test/image,https://example.test/specs,AM5,6,12,3.8,5.0,65,88,true,72" + Environment.NewLine);
        File.WriteAllText(Path.Combine(directory.Path, "case.csv"),
            Headers["case.csv"] + Environment.NewLine +
            "sample-case,Example,Example Case,,https://example.test/image,https://example.test/specs,ATX|mATX,360,170,120|240|360,Black" + Environment.NewLine);

        var report = new CatalogLoader().Load(directory.Path);

        Assert.Empty(report.Issues);
        var cpu = Assert.IsType<CpuPart>(Assert.Single(report.Data.Parts.OfType<CpuPart>()));
        Assert.Equal(6, cpu.Cores);
        Assert.Equal(88, cpu.MaxPowerW);
        var pcCase = Assert.IsType<CasePart>(Assert.Single(report.Data.Parts.OfType<CasePart>()));
        Assert.Equal(["ATX", "mATX"], pcCase.SupportedForms);
        Assert.Equal(["120", "240", "360"], pcCase.RadiatorSupport);
    }

    [Fact]
    public void ReportsMissingRequiredColumns()
    {
        using var directory = new TemporaryDirectory();
        WriteEmptyCatalog(directory.Path);
        File.WriteAllText(Path.Combine(directory.Path, "cpu.csv"),
            string.Join(',', Headers["cpu.csv"].Split(',').Where(column => column != "max_power_w")) + Environment.NewLine);

        var report = new CatalogLoader().Load(directory.Path);

        var issue = Assert.Single(report.Issues, item => item.Code == "MISSING_COLUMN");
        Assert.Equal("max_power_w", issue.Message.Split('\'')[1]);
        Assert.Empty(report.Data.Parts);
    }

    [Fact]
    public void ReportsInvalidNumericValues()
    {
        using var directory = new TemporaryDirectory();
        WriteEmptyCatalog(directory.Path);
        File.WriteAllText(Path.Combine(directory.Path, "cpu.csv"),
            Headers["cpu.csv"] + Environment.NewLine +
            "sample-cpu,Example,Example CPU,,https://example.test/image,https://example.test/specs,AM5,not-a-number,12,3.8,5.0,65,88,true,72" + Environment.NewLine);

        var report = new CatalogLoader().Load(directory.Path);

        Assert.Contains(report.Issues, item => item.Code == "INVALID_CSV_VALUE" && item.File == "cpu.csv");
    }

    [Fact]
    public void ValidatorFindsDuplicateIdsAndUnknownPriceReferences()
    {
        var cpu = new CpuPart { Id = "sample-cpu", Brand = "Example", Name = "CPU" };
        var offer = new PriceOffer("removed-part", "Unknown Store", 100m, "https://example.test", true, new DateOnly(2026, 11, 1));
        var data = new CatalogData([cpu, cpu], [offer], []);

        var issues = new CatalogValidator().Validate(data, Path.GetTempPath(), new DateOnly(2026, 12, 2));

        Assert.Contains(issues, issue => issue.Code == "DUPLICATE_ID");
        Assert.Contains(issues, issue => issue.Code == "UNKNOWN_PRICE_PART");
        Assert.Contains(issues, issue => issue.Code == "UNKNOWN_STORE");
        Assert.Contains(issues, issue => issue.Code == "STALE_PRICE");
    }

    [Fact]
    public void ValidatorRejectsPerformanceScoresOutsideZeroToOneHundred()
    {
        var data = new CatalogData(
            [new CpuPart { Id = "sample-cpu", PerfScore = 100.1m }, new GpuPart { Id = "sample-gpu", PerfScore = -0.1m }],
            [],
            []);

        var issues = new CatalogValidator().Validate(data, Path.GetTempPath(), new DateOnly(2026, 12, 2));

        Assert.Equal(2, issues.Count(issue => issue.Code == "INVALID_PERF_SCORE"));
    }

    private static void WriteEmptyCatalog(string directory)
    {
        foreach (var (fileName, header) in Headers)
        {
            File.WriteAllText(Path.Combine(directory, fileName), header + Environment.NewLine);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"pcbuilder-tests-{Guid.NewGuid():N}");

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
