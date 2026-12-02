using PcBuilder.Core.Models;

namespace PcBuilder.Core.Compatibility;

public sealed class CompatibilityEngine(IEnumerable<ICompatibilityRule> rules)
{
    private readonly IReadOnlyList<ICompatibilityRule> _rules = rules.ToArray();

    public IReadOnlyList<RuleResult> Evaluate(Build build, PartCatalog catalog) =>
        _rules.Select(rule => rule.Evaluate(build, catalog)).ToArray();
}
