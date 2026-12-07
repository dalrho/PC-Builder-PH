using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PcBuilder.Data.Auth;

public sealed class SupabaseAuthClient(HttpClient httpClient, string? projectUrl, string? publishableKey)
{
    public async Task<PasswordAuthResult> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            HttpMethod.Post,
            "auth/v1/token?grant_type=password",
            new { email, password },
            cancellationToken);

        return MapSession(response);
    }

    public async Task<PasswordAuthResult?> SignUpAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            HttpMethod.Post,
            "auth/v1/signup",
            new { email, password },
            cancellationToken);

        return !string.IsNullOrWhiteSpace(response.AccessToken) && response.User is not null
            ? MapSession(response)
            : null;
    }

    public async Task SignOutAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        var endpoint = BuildEndpoint("auth/v1/logout");
        using var request = CreateRequest(HttpMethod.Post, endpoint, content: null);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return;
        }

        await EnsureSuccessAsync(response, "sign out", cancellationToken);
    }

    private async Task<AuthSessionResponse> SendAsync(HttpMethod method, string relativePath, object body, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, BuildEndpoint(relativePath), JsonContent.Create(body));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, relativePath.Contains("signup", StringComparison.Ordinal) ? "sign up" : "sign in", cancellationToken);
        return await response.Content.ReadFromJsonAsync<AuthSessionResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Supabase Auth returned an empty response.");
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, Uri endpoint, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, endpoint) { Content = content };
        request.Headers.TryAddWithoutValidation("apikey", publishableKey);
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
            HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized => "Email or password was not accepted.",
            HttpStatusCode.TooManyRequests => "Too many attempts. Wait a moment and try again.",
            _ => $"Supabase could not {operation} right now (HTTP {(int)response.StatusCode})."
        };

        // Read the body to completion before disposing the response, without logging credentials or server details.
        await response.Content.ReadAsStringAsync(cancellationToken);
        throw new SupabaseAuthException(message);
    }

    private static PasswordAuthResult MapSession(AuthSessionResponse response)
    {
        if (string.IsNullOrWhiteSpace(response.AccessToken) || response.User is null || string.IsNullOrWhiteSpace(response.User.Id))
        {
            throw new InvalidDataException("Supabase Auth did not return a signed-in session.");
        }

        return new PasswordAuthResult(response.AccessToken, response.User.Id, response.User.Email ?? string.Empty, response.ExpiresIn ?? 3600);
    }

    private sealed record AuthSessionResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int? ExpiresIn,
        [property: JsonPropertyName("user")] AuthUser? User);

    private sealed record AuthUser(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("email")] string? Email);
}

public sealed record PasswordAuthResult(string AccessToken, string UserId, string Email, int ExpiresInSeconds);

public sealed class SupabaseAuthException(string message) : Exception(message);
