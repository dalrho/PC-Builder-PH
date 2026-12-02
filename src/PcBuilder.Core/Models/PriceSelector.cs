namespace PcBuilder.Core.Models;

public static class PriceSelector
{
    public static PriceOffer? Select(IEnumerable<PriceOffer> offers)
    {
        var candidates = offers.ToArray();
        return candidates.Where(offer => offer.InStock).OrderBy(offer => offer.PricePhp).FirstOrDefault()
            ?? candidates.OrderBy(offer => offer.PricePhp).FirstOrDefault();
    }
}
