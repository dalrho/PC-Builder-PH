using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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

        await EnsureSuccessAsync(response, isSignUp: false, cancellationToken);
    }

    private async Task<AuthSessionResponse> SendAsync(HttpMethod method, string relativePath, object body, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, BuildEndpoint(relativePath), JsonContent.Create(body));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, relativePath.Contains("signup", StringComparison.Ordinal), cancellationToken);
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

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, bool isSignUp, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new SupabaseAuthException(MapError(response.StatusCode, body, isSignUp));
    }

    private static string MapError(HttpStatusCode statusCode, string body, bool isSignUp)
    {
        var error = ReadErrorFields(body);
        var combined = $"{error.Code} {error.Message}".ToLowerInvariant();

        if (isSignUp)
        {
            if (combined.Contains("over_email_send_rate_limit", StringComparison.Ordinal)
                || combined.Contains("email rate limit exceeded", StringComparison.Ordinal))
            {
                return "email-rate-limit";
            }

            if (combined.Contains("email_address_not_authorized", StringComparison.Ordinal))
            {
                return "email-not-authorized";
            }

            if (combined.Contains("signup_disabled", StringComparison.Ordinal)
                || combined.Contains("email_provider_disabled", StringComparison.Ordinal)
                || combined.Contains("signups not allowed", StringComparison.Ordinal)
                || combined.Contains("signup is disabled", StringComparison.Ordinal)
                || combined.Contains("email provider is disabled", StringComparison.Ordinal))
            {
                return "signup-disabled";
            }

            if (combined.Contains("user_already_exists", StringComparison.Ordinal)
                || combined.Contains("email_exists", StringComparison.Ordinal)
                || combined.Contains("already registered", StringComparison.Ordinal)
                || combined.Contains("already been registered", StringComparison.Ordinal))
            {
                return "account-exists";
            }

            if (combined.Contains("weak_password", StringComparison.Ordinal)
                || combined.Contains("password should", StringComparison.Ordinal)
                || combined.Contains("password is too", StringComparison.Ordinal))
            {
                return "signup-password";
            }

            if (combined.Contains("email_address_invalid", StringComparison.Ordinal)
                || combined.Contains("invalid email", StringComparison.Ordinal))
            {
                return "signup-email";
            }
        }

        if (statusCode == HttpStatusCode.TooManyRequests)
        {
            return "rate-limit";
        }

        if (statusCode == HttpStatusCode.Unauthorized || statusCode == HttpStatusCode.BadRequest && !isSignUp)
        {
            return "credentials";
        }

        return "signup-failed";
    }

    private static (string Code, string Message) ReadErrorFields(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            return (
                GetString(root, "code") ?? GetString(root, "error") ?? string.Empty,
                GetString(root, "msg") ?? GetString(root, "message") ?? GetString(root, "error_description") ?? string.Empty);
        }
        catch (JsonException)
        {
            return (string.Empty, string.Empty);
        }
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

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

public sealed class SupabaseAuthException(string errorCode) : Exception(errorCode)
{
    public string ErrorCode { get; } = errorCode;
}
