using System.Net;
using System.Text;
using PcBuilder.Core.Models;
using PcBuilder.Data.Catalog;

namespace PcBuilder.Tests;

public sealed class SupabaseCatalogReaderTests
{
    [Fact]
    public async Task LoadsCatalogTablesWithPublishableKeyAndMapsTypedPartSpecifications()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            Assert.Equal("sb_publishable_test", request.Headers.GetValues("apikey").Single());
            Assert.False(request.Headers.Contains("Authorization"));

            var response = request.RequestUri!.AbsolutePath switch
            {
                "/rest/v1/categories" => """[{"slug":"cpu"},{"slug":"motherboard"},{"slug":"memory"},{"slug":"gpu"},{"slug":"storage"},{"slug":"psu"},{"slug":"case"},{"slug":"cooler"}]""",
                "/rest/v1/parts" => """[{"id":"cpu-test","category_slug":"cpu","brand":"AMD","name":"Ryzen 5 Test","image_file":"parts/cpu/test.png","image_source_url":"https://images.example/test.png","spec_source_url":"https://specs.example/test","specifications":{"Id":"cpu-test","Brand":"AMD","Name":"Ryzen 5 Test","Socket":"AM5","Cores":6,"Threads":12,"BaseGhz":3.8,"BoostGhz":5.1,"TdpW":65,"MaxPowerW":88,"HasIgpu":true,"PerfScore":73.1}}]""",
                "/rest/v1/price_offers" => """[{"part_id":"cpu-test","store_name":"Test Store","price_php":10000,"url":"https://store.example/test","in_stock":true,"updated":"2026-12-07"}]""",
                "/rest/v1/stores" => """[{"name":"Test Store","website":"https://store.example","logo_file":"","notes":""}]""",
                _ => throw new InvalidOperationException($"Unexpected request path {request.RequestUri.AbsolutePath}")
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json")
            };
        });

        var reader = new SupabaseCatalogReader(
            new HttpClient(handler),
            "https://project.example.supabase.co",
            "sb_publishable_test");

        var report = await reader.LoadAsync();

        var cpu = Assert.IsType<CpuPart>(Assert.Single(report.Data.Parts));
        Assert.Equal("AM5", cpu.Socket);
        Assert.Equal(88, cpu.MaxPowerW);
        Assert.Equal(10000m, Assert.Single(report.Data.PriceOffers).PricePhp);
        Assert.Equal("Test Store", Assert.Single(report.Data.Stores).Name);
    }

    [Fact]
    public async Task RejectsMissingSupabaseConfiguration()
    {
        var reader = new SupabaseCatalogReader(new HttpClient(new StubHttpMessageHandler(_ =>
            throw new InvalidOperationException("A request should not be sent."))), null, null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => reader.LoadAsync());
        Assert.Contains("Supabase:Url", exception.Message, StringComparison.Ordinal);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
