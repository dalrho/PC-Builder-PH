using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PcBuilder.Core.Models;

namespace PcBuilder.Data.Catalog;

public sealed class SupabaseCatalogReader(HttpClient httpClient, string? projectUrl, string? apiKey)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<CatalogLoadReport> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(projectUrl, UriKind.Absolute, out var projectUri)
            || (projectUri.Scheme != Uri.UriSchemeHttps && projectUri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("Catalog:Provider is Supabase, but Supabase:Url is missing or invalid.");
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Catalog:Provider is Supabase, but Supabase:PublishableKey is missing.");
        }

        var categories = await GetRowsAsync<CategoryRow>(projectUri, "categories", "select=slug,name,sort_order&order=sort_order.asc", cancellationToken);
        var categorySlugs = categories.Select(category => category.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var requiredCategories = new[] { "cpu", "motherboard", "memory", "gpu", "storage", "psu", "case", "cooler" };
        var missingCategories = requiredCategories.Where(category => !categorySlugs.Contains(category)).ToArray();
        if (missingCategories.Length > 0)
        {
            throw new InvalidDataException($"Supabase catalog is missing categories: {string.Join(", ", missingCategories)}.");
        }

        var partRows = await GetRowsAsync<PartRow>(
            projectUri,
            "parts",
            "select=id,category_slug,brand,name,image_file,image_source_url,spec_source_url,specifications&order=category_slug.asc,name.asc",
            cancellationToken);
        var parts = partRows.Select(MapPart).ToArray();

        var offerRows = await GetRowsAsync<OfferRow>(
            projectUri,
            "price_offers",
            "select=part_id,store_name,price_php,url,in_stock,updated&order=part_id.asc,price_php.asc",
            cancellationToken);
        var offers = offerRows.Select(row => new PriceOffer(
            row.PartId,
            row.StoreName,
            row.PricePhp,
            row.Url,
            row.InStock,
            row.Updated)).ToArray();

        var stores = await GetRowsAsync<StoreRow>(
            projectUri,
            "stores",
            "select=name,website,logo_file,notes&order=name.asc",
            cancellationToken);

        if (parts.Length == 0)
        {
            throw new InvalidDataException("Supabase returned no parts. Import the CSV catalog before enabling the Supabase provider.");
        }

        return new CatalogLoadReport(
            new CatalogData(parts, offers, stores.Select(row => new Store(row.Name, row.Website, row.LogoFile, row.Notes)).ToArray()),
            []);
    }

    private async Task<T[]> GetRowsAsync<T>(Uri projectUri, string table, string query, CancellationToken cancellationToken)
    {
        var endpoint = new Uri(projectUri, $"rest/v1/{table}?{query}");
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.TryAddWithoutValidation("apikey", apiKey);

        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Supabase catalog request for '{table}' failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
        }

        return await response.Content.ReadFromJsonAsync<T[]>(JsonOptions, cancellationToken)
            ?? throw new InvalidDataException($"Supabase returned an empty or invalid response for '{table}'.");
    }

    private static Part MapPart(PartRow row)
    {
        if (row.Specifications.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"Part '{row.Id}' has no JSON object in its specifications field.");
        }

        Part part = row.CategorySlug.ToLowerInvariant() switch
        {
            "cpu" => Deserialize<CpuPart>(row),
            "motherboard" => Deserialize<MotherboardPart>(row),
            "memory" => Deserialize<MemoryPart>(row),
            "gpu" => Deserialize<GpuPart>(row),
            "storage" => Deserialize<StoragePart>(row),
            "psu" => Deserialize<PsuPart>(row),
            "case" => Deserialize<CasePart>(row),
            "cooler" => Deserialize<CoolerPart>(row),
            _ => throw new InvalidDataException($"Part '{row.Id}' has unknown category '{row.CategorySlug}'.")
        };

        return part with
        {
            Id = row.Id,
            Brand = row.Brand,
            Name = row.Name,
            ImageFile = row.ImageFile,
            ImageSourceUrl = row.ImageSourceUrl,
            SpecSourceUrl = row.SpecSourceUrl
        };
    }

    private static TPart Deserialize<TPart>(PartRow row) where TPart : Part =>
        JsonSerializer.Deserialize<TPart>(row.Specifications.GetRawText(), JsonOptions)
        ?? throw new InvalidDataException($"Part '{row.Id}' has invalid specifications.");

    private sealed record CategoryRow(
        [property: JsonPropertyName("slug")] string Slug,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("sort_order")] int SortOrder);

    private sealed record PartRow(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("category_slug")] string CategorySlug,
        [property: JsonPropertyName("brand")] string Brand,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("image_file")] string ImageFile,
        [property: JsonPropertyName("image_source_url")] string ImageSourceUrl,
        [property: JsonPropertyName("spec_source_url")] string SpecSourceUrl,
        [property: JsonPropertyName("specifications")] JsonElement Specifications);

    private sealed record OfferRow(
        [property: JsonPropertyName("part_id")] string PartId,
        [property: JsonPropertyName("store_name")] string StoreName,
        [property: JsonPropertyName("price_php")] decimal PricePhp,
        [property: JsonPropertyName("url")] string Url,
        [property: JsonPropertyName("in_stock")] bool InStock,
        [property: JsonPropertyName("updated")] DateOnly Updated);

    private sealed record StoreRow(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("website")] string Website,
        [property: JsonPropertyName("logo_file")] string LogoFile,
        [property: JsonPropertyName("notes")] string Notes);
}
