using System.Net;
using System.Text;
using System.Text.Json;
using PcBuilder.Data.Builds;

namespace PcBuilder.Tests;

public sealed class SupabaseBuildClientTests
{
    [Fact]
    public async Task CreateSavesOwnerBuildAndSelectedPartsWithTheUserJwt()
    {
        var requestIndex = 0;
        var handler = new StubHandler(async request =>
        {
            Assert.Equal("sb_publishable_test", request.Headers.GetValues("apikey").Single());
            Assert.Equal("Bearer user-access-jwt", request.Headers.Authorization?.ToString());

            switch (requestIndex++)
            {
                case 0:
                    Assert.Equal(HttpMethod.Post, request.Method);
                    Assert.Equal("/rest/v1/builds", request.RequestUri!.AbsolutePath);
                    using (var body = await JsonDocument.ParseAsync(await request.Content!.ReadAsStreamAsync()))
                    {
                        Assert.Equal("a901298e-93a0-4592-8687-8c20f9928c02", body.RootElement.GetProperty("owner_id").GetString());
                        Assert.Equal("My gaming build", body.RootElement.GetProperty("name").GetString());
                    }
                    return Json("""[{"id":"11111111-1111-4111-8111-111111111111","name":"My gaming build","created_at":"2026-12-07T12:00:00Z","updated_at":"2026-12-07T12:00:00Z","build_items":[]}]""");
                case 1:
                    Assert.Equal(HttpMethod.Delete, request.Method);
                    Assert.Equal("/rest/v1/build_items", request.RequestUri!.AbsolutePath);
                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                case 2:
                    Assert.Equal(HttpMethod.Post, request.Method);
                    Assert.Equal("/rest/v1/build_items", request.RequestUri!.AbsolutePath);
                    using (var body = await JsonDocument.ParseAsync(await request.Content!.ReadAsStreamAsync()))
                    {
                        var item = body.RootElement[0];
                        Assert.Equal("11111111-1111-4111-8111-111111111111", item.GetProperty("build_id").GetString());
                        Assert.Equal("cpu", item.GetProperty("slot").GetString());
                        Assert.Equal("amd-ryzen-5-7600", item.GetProperty("part_id").GetString());
                    }
                    return new HttpResponseMessage(HttpStatusCode.Created);
                default:
                    throw new InvalidOperationException("Unexpected request.");
            }
        });

        var client = new SupabaseBuildClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");
        var saved = await client.CreateAsync(
            "user-access-jwt",
            "a901298e-93a0-4592-8687-8c20f9928c02",
            "My gaming build",
            new Dictionary<string, string> { ["Cpu"] = "amd-ryzen-5-7600" });

        Assert.Equal("11111111-1111-4111-8111-111111111111", saved.Id);
        Assert.Equal("amd-ryzen-5-7600", saved.PartIds["Cpu"]);
        Assert.Equal(3, requestIndex);
    }

    [Fact]
    public async Task ListReturnsOnlyRowsSupabaseExposesToTheUserToken()
    {
        var handler = new StubHandler(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("Bearer user-access-jwt", request.Headers.Authorization?.ToString());
            Assert.Contains("build_items(slot,part_id)", request.RequestUri!.Query, StringComparison.Ordinal);
            return Json("""[{"id":"11111111-1111-4111-8111-111111111111","name":"Saved","created_at":"2026-12-07T12:00:00Z","updated_at":"2026-12-07T12:00:00Z","build_items":[{"slot":"cpu","part_id":"amd-ryzen-5-7600"}]}]""");
        });

        var client = new SupabaseBuildClient(new HttpClient(handler), "https://project.supabase.co", "sb_publishable_test");
        var builds = await client.ListAsync("user-access-jwt");

        var saved = Assert.Single(builds);
        Assert.Equal("Saved", saved.Name);
        Assert.Equal("amd-ryzen-5-7600", saved.PartIds["cpu"]);
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responseFactory) : HttpMessageHandler
    {
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
            : this(request => Task.FromResult(responseFactory(request)))
        {
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request);
    }
}
