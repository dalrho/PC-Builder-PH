namespace PcBuilder.Web.Services;

public sealed class CatalogSearchState
{
    public string Query { get; private set; } = string.Empty;
    public event Action? Changed;

    public void SetQuery(string? query)
    {
        Query = query?.Trim() ?? string.Empty;
        Changed?.Invoke();
    }
}
