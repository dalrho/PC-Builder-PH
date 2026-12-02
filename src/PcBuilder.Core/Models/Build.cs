namespace PcBuilder.Core.Models;

public enum SlotKind
{
    Cpu,
    Motherboard,
    Memory,
    Gpu,
    Storage,
    Psu,
    Case,
    Cooler
}

public enum RuleStatus
{
    Pass,
    Note,
    Error,
    Waiting
}

public sealed record Build(IReadOnlyDictionary<SlotKind, string?> PartIds);

public sealed record RuleResult(
    string RuleId,
    RuleStatus Status,
    string Message,
    SlotKind SlotA,
    SlotKind SlotB);

public interface ICompatibilityRule
{
    RuleResult Evaluate(Build build, PartCatalog catalog);
}
