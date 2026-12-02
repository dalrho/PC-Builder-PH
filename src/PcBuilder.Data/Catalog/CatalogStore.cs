namespace PcBuilder.Data.Catalog;

public sealed class CatalogStore
{
    public CatalogLoadReport? Current { get; private set; }

    public void Set(CatalogLoadReport report) => Current = report;
}
