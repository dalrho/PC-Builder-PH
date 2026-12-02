namespace PcBuilder.Core.Models;

public sealed record PriceOffer(
    string PartId,
    string Store,
    decimal PricePhp,
    string Url,
    bool InStock,
    DateOnly Updated);

public sealed record Store(
    string Name,
    string Website,
    string LogoFile,
    string Notes);

public sealed class PartCatalog(IEnumerable<Part> parts)
{
    private readonly IReadOnlyDictionary<string, Part> _byId = parts
        .ToDictionary(part => part.Id, StringComparer.OrdinalIgnoreCase);

    public IEnumerable<Part> All => _byId.Values;

    public Part? Find(string id) => _byId.GetValueOrDefault(id);

    public IEnumerable<TPart> GetByType<TPart>() where TPart : Part =>
        _byId.Values.OfType<TPart>();
}

public sealed class PriceBook(IEnumerable<PriceOffer> offers)
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<PriceOffer>> _byPartId = offers
        .GroupBy(offer => offer.PartId, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(
            group => group.Key,
            group => (IReadOnlyList<PriceOffer>)group.ToArray(),
            StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<PriceOffer> GetOffers(string partId) =>
        _byPartId.GetValueOrDefault(partId, Array.Empty<PriceOffer>());
}
