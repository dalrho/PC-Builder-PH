using PcBuilder.Data.Catalog;

namespace PcBuilder.Web.Services;

public sealed class CatalogInitializationService(
    CatalogLoader loader,
    CatalogValidator validator,
    CatalogStore store,
    SupabaseCatalogReader supabaseReader,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<CatalogInitializationService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var provider = configuration["Catalog:Provider"] ?? "Csv";
        CatalogLoadReport loaded;
        if (provider.Equals("Supabase", StringComparison.OrdinalIgnoreCase))
        {
            loaded = await supabaseReader.LoadAsync(cancellationToken);
        }
        else if (provider.Equals("Csv", StringComparison.OrdinalIgnoreCase))
        {
            var dataDirectory = Path.Combine(environment.ContentRootPath, "Data");
            loaded = loader.Load(dataDirectory);
        }
        else
        {
            throw new InvalidOperationException($"Unknown Catalog:Provider '{provider}'. Use 'Csv' or 'Supabase'.");
        }

        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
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
        logger.LogInformation("Loaded {PartCount} parts, {OfferCount} price offers, and {StoreCount} stores from {Provider}.",
            report.Data.Parts.Count, report.Data.PriceOffers.Count, report.Data.Stores.Count, provider);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
