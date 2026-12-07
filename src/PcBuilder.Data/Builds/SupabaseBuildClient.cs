using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PcBuilder.Data.Builds;

public sealed class SupabaseBuildClient(HttpClient httpClient, string? projectUrl, string? publishableKey)
{
    public async Task<IReadOnlyList<PersistentBuild>> ListAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        var rows = await SendAsync<BuildRow[]>(
            HttpMethod.Get,
            "rest/v1/builds?select=id,name,created_at,updated_at,build_items(slot,part_id)&order=updated_at.desc",
            accessToken,
            content: null,
            cancellationToken);

        return rows.Select(row => new PersistentBuild(
            row.Id.ToString(),
            row.Name,
            row.UpdatedAt,
            (row.Items ?? []).Where(item => item.PartId is not null)
                .ToDictionary(item => item.Slot, item => item.PartId!, StringComparer.OrdinalIgnoreCase)))
            .ToArray();
    }

    public async Task<PersistentBuild> CreateAsync(
        string accessToken,
        string ownerId,
        string name,
        IReadOnlyDictionary<string, string> partIds,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(ownerId, out var ownerGuid))
        {
            throw new InvalidOperationException("Your Supabase account ID is invalid. Sign in again.");
        }

        var endpoint = "rest/v1/builds?select=id,name,created_at,updated_at";
        using var request = CreateRequest(HttpMethod.Post, endpoint, accessToken, JsonContent.Create(new { owner_id = ownerGuid, name }));
        request.Headers.TryAddWithoutValidation("Prefer", "return=representation");
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "create saved build", cancellationToken);
        var rows = await response.Content.ReadFromJsonAsync<BuildRow[]>(cancellationToken: cancellationToken) ?? [];
        var row = rows.FirstOrDefault() ?? throw new InvalidDataException("Supabase did not return the new saved build.");

        try
        {
            await ReplaceItemsAsync(accessToken, row.Id, partIds, cancellationToken);
        }
        catch
        {
            await DeleteAsync(accessToken, row.Id.ToString(), cancellationToken);
            throw;
        }

        return new PersistentBuild(row.Id.ToString(), row.Name, row.UpdatedAt, Copy(partIds));
    }

    public async Task<PersistentBuild> UpdateAsync(
        string accessToken,
        string buildId,
        string name,
        IReadOnlyDictionary<string, string> partIds,
        CancellationToken cancellationToken = default)
    {
        var id = ParseId(buildId);
        using (var request = CreateRequest(
                   HttpMethod.Patch,
                   $"rest/v1/builds?id=eq.{id:D}",
                   accessToken,
                   JsonContent.Create(new { name, updated_at = DateTimeOffset.UtcNow })))
        using (var response = await httpClient.SendAsync(request, cancellationToken))
        {
            await EnsureSuccessAsync(response, "update saved build", cancellationToken);
            if (response.Headers.TryGetValues("Content-Range", out var ranges)
                && ranges.Any(range => range.EndsWith("/0", StringComparison.Ordinal)))
            {
                throw new KeyNotFoundException("That saved build could not be found for your account.");
            }
        }

        await ReplaceItemsAsync(accessToken, id, partIds, cancellationToken);
        return new PersistentBuild(buildId, name, DateTimeOffset.UtcNow, Copy(partIds));
    }

    public async Task DeleteAsync(string accessToken, string buildId, CancellationToken cancellationToken = default)
    {
        var id = ParseId(buildId);
        using var request = CreateRequest(HttpMethod.Delete, $"rest/v1/builds?id=eq.{id:D}", accessToken, content: null);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "delete saved build", cancellationToken);
    }

    private async Task ReplaceItemsAsync(
        string accessToken,
        Guid buildId,
        IReadOnlyDictionary<string, string> partIds,
        CancellationToken cancellationToken)
    {
        using (var deleteRequest = CreateRequest(
                   HttpMethod.Delete,
                   $"rest/v1/build_items?build_id=eq.{buildId:D}",
                   accessToken,
                   content: null))
        using (var deleteResponse = await httpClient.SendAsync(deleteRequest, cancellationToken))
        {
            await EnsureSuccessAsync(deleteResponse, "replace saved build parts", cancellationToken);
        }

        if (partIds.Count == 0)
        {
            return;
        }

        var items = partIds.Select(item => new
        {
            build_id = buildId,
            slot = item.Key.ToLowerInvariant(),
            part_id = item.Value
        }).ToArray();
        using var insertRequest = CreateRequest(
            HttpMethod.Post,
            "rest/v1/build_items",
            accessToken,
            JsonContent.Create(items));
        using var insertResponse = await httpClient.SendAsync(insertRequest, cancellationToken);
        await EnsureSuccessAsync(insertResponse, "save build parts", cancellationToken);
    }

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string relativePath,
        string accessToken,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, relativePath, accessToken, content);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "load saved builds", cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Supabase returned an empty saved-build response.");
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, string accessToken, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, BuildEndpoint(relativePath)) { Content = content };
        request.Headers.TryAddWithoutValidation("apikey", publishableKey);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private Uri BuildEndpoint(string relativePath)
    {
        if (!Uri.TryCreate(projectUrl, UriKind.Absolute, out var projectUri)
            || (projectUri.Scheme != Uri.UriSchemeHttps && projectUri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("Supabase:Url is missing or invalid.");
        }

        if (string.IsNullOrWhiteSpace(publishableKey))
        {
            throw new InvalidOperationException("Supabase:PublishableKey is missing.");
        }

        return new Uri(projectUri, relativePath);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string operation, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Your sign-in has expired. Sign in again to continue.",
            HttpStatusCode.Forbidden => "Supabase denied this action. Check the saved-build Row Level Security policy.",
            HttpStatusCode.BadRequest => $"Supabase rejected the request to {operation}. Check the build name and selected parts.",
            _ => $"Could not {operation} right now (HTTP {(int)response.StatusCode}). Try again."
        };

        await response.Content.ReadAsStringAsync(cancellationToken);
        throw new SupabaseBuildException(message);
    }

    private static Guid ParseId(string id) =>
        Guid.TryParse(id, out var parsed) ? parsed : throw new ArgumentException("Saved build ID is invalid.", nameof(id));

    private static IReadOnlyDictionary<string, string> Copy(IReadOnlyDictionary<string, string> parts) =>
        new Dictionary<string, string>(parts, StringComparer.OrdinalIgnoreCase);

    private sealed record BuildRow(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt,
        [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
        [property: JsonPropertyName("build_items")] BuildItemRow[]? Items);

    private sealed record BuildItemRow(
        [property: JsonPropertyName("slot")] string Slot,
        [property: JsonPropertyName("part_id")] string? PartId);
}

public sealed record PersistentBuild(
    string Id,
    string Name,
    DateTimeOffset UpdatedAt,
    IReadOnlyDictionary<string, string> PartIds);

public sealed class SupabaseBuildException(string message) : Exception(message);
