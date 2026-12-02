using PcBuilder.Data.Catalog;

namespace PcBuilder.Web.Services;

public sealed class CatalogInitializationService(
    CatalogLoader loader,
    CatalogValidator validator,
    CatalogStore store,
    IWebHostEnvironment environment,
    ILogger<CatalogInitializationService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "Data");
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var loaded = loader.Load(dataDirectory);
        var validationIssues = validator.Validate(loaded.Data, webRoot);
        var report = loaded with { Issues = loaded.Issues.Concat(validationIssues).ToArray() };

        foreach (var issue in report.Issues)
        {
            if (issue.Severity == CatalogIssueSeverity.Error)
            {
                logger.LogError("Catalog {Code}: {Message} ({File}, row {Row})", issue.Code, issue.Message, issue.File, issue.Row);
            }
            else
            {
                logger.LogWarning("Catalog {Code}: {Message} ({File}, row {Row})", issue.Code, issue.Message, issue.File, issue.Row);
            }
        }

        if (report.HasErrors)
        {
            throw new InvalidDataException($"Catalog startup validation failed with {report.Issues.Count(issue => issue.Severity == CatalogIssueSeverity.Error)} error(s).");
        }

        store.Set(report);
        logger.LogInformation("Loaded {PartCount} parts, {OfferCount} price offers, and {StoreCount} stores.",
            report.Data.Parts.Count, report.Data.PriceOffers.Count, report.Data.Stores.Count);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
