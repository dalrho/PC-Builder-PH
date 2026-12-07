using System.Net;
using System.Text;
using PcBuilder.Data.Auth;

namespace PcBuilder.Tests;

public sealed class SupabaseAuthClientTests
{
    [Fact]
    public async Task PasswordSignInSendsPublishableKeyAndMapsSupabaseSession()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal("sb_publishable_test", request.Headers.GetValues("apikey").Single());
            Assert.False(request.Headers.Contains("Authorization"));
            Assert.Equal("/auth/v1/token", request.RequestUri!.AbsolutePath);
            Assert.Contains("grant_type=password", request.RequestUri.Query, StringComparison.Ordinal);
            return Json("""{"access_token":"user-jwt","expires_in":3600,"user":{"id":"a901298e-93a0-4592-8687-8c20f9928c02","email":"builder@example.com"}}""");
        });

        var client = new SupabaseAuthClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");
        var session = await client.SignInAsync("builder@example.com", "example-password");

        Assert.Equal("user-jwt", session.AccessToken);
        Assert.Equal("builder@example.com", session.Email);
        Assert.Equal(3600, session.ExpiresInSeconds);
    }

    [Fact]
    public async Task SignUpWithoutSessionReportsEmailConfirmationRequired()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal("/auth/v1/signup", request.RequestUri!.AbsolutePath);
            return Json("""{"access_token":null,"user":{"id":"a901298e-93a0-4592-8687-8c20f9928c02","email":"builder@example.com"}}""");
        });

        var client = new SupabaseAuthClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");

        Assert.Null(await client.SignUpAsync("builder@example.com", "example-password"));
    }

    [Fact]
    public async Task SignUpIdentifiesEmailSendingLimit()
    {
        var handler = new StubHandler(_ => Error(HttpStatusCode.TooManyRequests,
            """{"code":"over_email_send_rate_limit","msg":"email rate limit exceeded"}"""));
        var client = new SupabaseAuthClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");

        var exception = await Assert.ThrowsAsync<SupabaseAuthException>(
            () => client.SignUpAsync("builder@example.com", "example-password"));

        Assert.Equal("email-rate-limit", exception.ErrorCode);
    }

    [Fact]
    public async Task SignUpIdentifiesGeneralRequestRateLimit()
    {
        var handler = new StubHandler(_ => Error(HttpStatusCode.TooManyRequests,
            """{"code":"over_request_rate_limit","msg":"too many requests"}"""));
        var client = new SupabaseAuthClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");

        var exception = await Assert.ThrowsAsync<SupabaseAuthException>(
            () => client.SignUpAsync("builder@example.com", "example-password"));

        Assert.Equal("rate-limit", exception.ErrorCode);
    }

    [Fact]
    public async Task SignUpExplainsBuiltInEmailProviderRecipientRestriction()
    {
        var handler = new StubHandler(_ => Error(HttpStatusCode.UnprocessableEntity,
            """{"code":"email_address_not_authorized","msg":"Email address not authorized"}"""));
        var client = new SupabaseAuthClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");

        var exception = await Assert.ThrowsAsync<SupabaseAuthException>(
            () => client.SignUpAsync("builder@example.com", "example-password"));

        Assert.Equal("email-not-authorized", exception.ErrorCode);
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage Error(HttpStatusCode statusCode, string content) => new(statusCode)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
