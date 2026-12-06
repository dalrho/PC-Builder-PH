namespace PcBuilder.Web.Services;

public sealed class SavedBuild
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, string> PartIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTimeOffset SavedAt { get; set; }
}
