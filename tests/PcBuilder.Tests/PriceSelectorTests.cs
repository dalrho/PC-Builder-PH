using PcBuilder.Core.Models;

namespace PcBuilder.Tests;

public sealed class PriceSelectorTests
{
    [Fact]
    public void ChoosesLowestPricedInStockOfferEvenWhenAnOutOfStockOfferIsCheaper()
    {
        var selected = PriceSelector.Select(
        [
            Offer("Store A", 100m, inStock: false),
            Offer("Store B", 150m, inStock: true),
            Offer("Store C", 120m, inStock: true)
        ]);

        Assert.Equal("Store C", selected?.Store);
        Assert.Equal(120m, selected?.PricePhp);
    }

    [Fact]
    public void FallsBackToLowestPricedOutOfStockOffer()
    {
        var selected = PriceSelector.Select(
        [
            Offer("Store A", 200m, inStock: false),
            Offer("Store B", 175m, inStock: false)
        ]);

        Assert.Equal("Store B", selected?.Store);
        Assert.False(selected?.InStock);
    }

    [Fact]
    public void ReturnsNullWhenThereAreNoOffers()
    {
        Assert.Null(PriceSelector.Select([]));
    }

    private static PriceOffer Offer(string store, decimal price, bool inStock) =>
        new("part", store, price, $"https://{store.Replace(' ', '-').ToLowerInvariant()}.example/part", inStock, new DateOnly(2026, 12, 2));
}
