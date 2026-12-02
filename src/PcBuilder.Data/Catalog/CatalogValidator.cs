using System.Text.RegularExpressions;
using PcBuilder.Core.Models;

namespace PcBuilder.Data.Catalog;

public sealed partial class CatalogValidator
{
    private static readonly HashSet<string> FormFactors = ["ATX", "mATX", "ITX"];
    private static readonly HashSet<string> RamTypes = ["DDR4", "DDR5"];
    private static readonly HashSet<string> StorageKinds = ["NVMe", "SATA SSD", "HDD"];
    private static readonly HashSet<string> CoolerKinds = ["Air", "AIO"];
    private static readonly HashSet<string> PowerConnectors = ["none", "1x8pin", "2x8pin", "3x8pin", "12V-2x6"];

    public IReadOnlyList<CatalogValidationIssue> Validate(CatalogData data, string webRoot, DateOnly? today = null)
    {
        var issues = new List<CatalogValidationIssue>();
        var date = today ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in data.Parts)
        {
            if (!PartIdPattern().IsMatch(part.Id))
            {
                issues.Add(Error("INVALID_ID", $"Part id '{part.Id}' must contain only lowercase letters, digits, and hyphens."));
            }

            if (!ids.Add(part.Id))
            {
                issues.Add(Error("DUPLICATE_ID", $"Part id '{part.Id}' is used more than once."));
            }

            ValidatePartValues(part, issues);
            if (string.IsNullOrWhiteSpace(part.ImageFile) || !ImageExists(part.ImageFile, webRoot))
            {
                issues.Add(Warning("MISSING_IMAGE", $"Image file for '{part.Id}' was not found: {part.ImageFile}."));
            }

            if (part is CpuPart { PerfScore: null } or GpuPart { PerfScore: null })
            {
                issues.Add(Warning("MISSING_PERF_SCORE", $"Performance score is missing for '{part.Id}'."));
            }

            if (part is CpuPart { PerfScore: < 0 or > 100 } or GpuPart { PerfScore: < 0 or > 100 })
            {
                issues.Add(Error("INVALID_PERF_SCORE", $"Performance score for '{part.Id}' must be between 0 and 100."));
            }
        }

        var storeNames = data.Stores.Select(store => store.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var part in data.Parts.Where(part => data.PriceOffers.All(offer => !offer.PartId.Equals(part.Id, StringComparison.OrdinalIgnoreCase))))
        {
            issues.Add(Warning("MISSING_PRICE", $"No price offer is listed for '{part.Id}'."));
        }

        foreach (var offer in data.PriceOffers)
        {
            if (!ids.Contains(offer.PartId))
            {
                issues.Add(Error("UNKNOWN_PRICE_PART", $"Price row references unknown part id '{offer.PartId}'."));
            }

            if (offer.PricePhp < 0)
            {
                issues.Add(Error("INVALID_PRICE", $"Price for '{offer.PartId}' cannot be negative."));
            }

            if (!storeNames.Contains(offer.Store))
            {
                issues.Add(Warning("UNKNOWN_STORE", $"Store '{offer.Store}' from a price row is not listed in stores.csv."));
            }

            if (date.DayNumber - offer.Updated.DayNumber > 14)
            {
                issues.Add(Warning("STALE_PRICE", $"Price for '{offer.PartId}' was last checked on {offer.Updated:yyyy-MM-dd}."));
            }
        }

        return issues;
    }

    private static void ValidatePartValues(Part part, ICollection<CatalogValidationIssue> issues)
    {
        switch (part)
        {
            case MotherboardPart motherboard:
                ValidateAllowed(motherboard.FormFactor, FormFactors, "form_factor", motherboard.Id, issues);
                ValidateAllowed(motherboard.RamType, RamTypes, "ram_type", motherboard.Id, issues);
                break;
            case MemoryPart memory:
                ValidateAllowed(memory.RamType, RamTypes, "ram_type", memory.Id, issues);
                break;
            case GpuPart gpu:
                ValidateAllowed(gpu.PowerConnector, PowerConnectors, "power_connector", gpu.Id, issues);
                break;
            case StoragePart storage:
                ValidateAllowed(storage.Kind, StorageKinds, "kind", storage.Id, issues);
                break;
            case CasePart pcCase:
                foreach (var form in pcCase.SupportedForms)
                {
                    ValidateAllowed(form, FormFactors, "supported_forms", pcCase.Id, issues);
                }
                break;
            case CoolerPart cooler:
                ValidateAllowed(cooler.Kind, CoolerKinds, "kind", cooler.Id, issues);
                break;
        }
    }

    private static void ValidateAllowed(string value, HashSet<string> allowed, string field, string id, ICollection<CatalogValidationIssue> issues)
    {
        if (value.Length > 0 && !allowed.Contains(value))
        {
            issues.Add(Error("INVALID_ALLOWED_VALUE", $"'{value}' is not an allowed {field} value on '{id}'."));
        }
    }

    private static bool ImageExists(string relativePath, string webRoot)
    {
        var root = Path.GetFullPath(webRoot) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(webRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(root, StringComparison.Ordinal) && File.Exists(path);
    }

    private static CatalogValidationIssue Error(string code, string message) =>
        new(CatalogIssueSeverity.Error, code, message);

    private static CatalogValidationIssue Warning(string code, string message) =>
        new(CatalogIssueSeverity.Warning, code, message);

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex PartIdPattern();
}
