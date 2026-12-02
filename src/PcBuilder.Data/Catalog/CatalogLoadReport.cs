using PcBuilder.Core.Models;

namespace PcBuilder.Data.Catalog;

public enum CatalogIssueSeverity
{
    Warning,
    Error
}

public sealed record CatalogValidationIssue(
    CatalogIssueSeverity Severity,
    string Code,
    string Message,
    string? File = null,
    int? Row = null);

public sealed record CatalogData(
    IReadOnlyList<Part> Parts,
    IReadOnlyList<PriceOffer> PriceOffers,
    IReadOnlyList<Store> Stores);

public sealed record CatalogLoadReport(
    CatalogData Data,
    IReadOnlyList<CatalogValidationIssue> Issues)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == CatalogIssueSeverity.Error);
}
