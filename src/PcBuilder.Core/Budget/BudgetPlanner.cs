using PcBuilder.Core.Compatibility;
using PcBuilder.Core.Models;
using PcBuilder.Core.Performance;

namespace PcBuilder.Core.Budget;

public sealed record BudgetPlanItem(SlotKind Slot, Part Part, PriceOffer Offer, decimal AllocationPhp);

public sealed record BudgetPlan(
    decimal BudgetPhp,
    PerformanceUseCase UseCase,
    IReadOnlyList<BudgetPlanItem> Items,
    decimal TotalPhp,
    bool IsOverBudget,
    bool IsComplete,
    IReadOnlyList<RuleResult> Compatibility,
    string Message);

public sealed class BudgetPlanner(CompatibilityEngine compatibility)
{
    private static readonly SlotKind[] SelectionOrder =
    [
        SlotKind.Cpu, SlotKind.Motherboard, SlotKind.Memory, SlotKind.Gpu,
        SlotKind.Case, SlotKind.Psu, SlotKind.Cooler, SlotKind.Storage
    ];

    public BudgetPlan Plan(
        decimal budgetPhp,
        PerformanceUseCase useCase,
        IReadOnlyDictionary<SlotKind, decimal> allocations,
        IReadOnlyList<Part> parts,
        IReadOnlyList<PriceOffer> offers)
    {
        if (budgetPhp <= 0)
            throw new ArgumentOutOfRangeException(nameof(budgetPhp), "Budget must be positive.");

        var catalog = new PartCatalog(parts);
        var priceByPart = parts.ToDictionary(
            part => part.Id,
            part => PriceSelector.Select(offers.Where(offer => offer.PartId.Equals(part.Id, StringComparison.OrdinalIgnoreCase))),
            StringComparer.OrdinalIgnoreCase);
        var selected = new Dictionary<SlotKind, Part>();
        var carry = 0m;

        foreach (var slot in SelectionOrder)
        {
            var allocation = budgetPhp * Math.Clamp(allocations.GetValueOrDefault(slot), 0m, 1m);
            var available = allocation + carry;
            var candidates = Candidates(slot, parts, priceByPart, selected, catalog)
                .Where(candidate => candidate.Offer!.PricePhp <= available &&
                                    selected.Values.Sum(part => priceByPart[part.Id]!.PricePhp) + candidate.Offer.PricePhp <= budgetPhp)
                .ToArray();

            var chosen = Choose(candidates, slot);
            if (chosen is null)
            {
                carry = available;
                continue;
            }

            selected[slot] = chosen.Value.Part;
            carry = available - chosen.Value.Offer!.PricePhp;
        }

        if (selected.Count == SelectionOrder.Length)
            UpgradeGpu(selected, priceByPart, budgetPhp, catalog);

        var finalBuild = ToBuild(selected);
        var results = compatibility.Evaluate(finalBuild, catalog);
        var complete = selected.Count == SelectionOrder.Length && results.All(result => result.Status is not RuleStatus.Error and not RuleStatus.Waiting);
        var total = selected.Values.Sum(part => priceByPart[part.Id]?.PricePhp ?? 0m);

        if (!complete || total > budgetPhp)
        {
            var cheapest = FindCheapestCompatible(parts, catalog, priceByPart);
            if (cheapest is not null)
            {
                selected = cheapest;
                finalBuild = ToBuild(selected);
                results = compatibility.Evaluate(finalBuild, catalog);
                complete = true;
                total = selected.Values.Sum(part => priceByPart[part.Id]!.PricePhp);
                var overBudget = total > budgetPhp;
                return CreatePlan(budgetPhp, useCase, selected, priceByPart, total, overBudget, complete, results,
                    overBudget
                        ? $"The budget is too low for a complete compatible build. Showing the cheapest listed compatible build, which is ₱{(total - budgetPhp):N0} over budget."
                        : "The preferred allocation could not fill every slot. Showing the cheapest complete compatible build within your budget.", allocations);
            }
        }

        var isOverBudget = total > budgetPhp;
        var message = complete
            ? isOverBudget ? "The cheapest compatible build is over budget." : "This suggested build fits your budget and passes the compatibility checks."
            : "There is not enough priced, compatible catalog data to assemble a complete build.";
        return CreatePlan(budgetPhp, useCase, selected, priceByPart, total, isOverBudget, complete, results, message, allocations);
    }

    private void UpgradeGpu(
        IDictionary<SlotKind, Part> selected,
        IReadOnlyDictionary<string, PriceOffer?> priceByPart,
        decimal budget,
        PartCatalog catalog)
    {
        if (!selected.TryGetValue(SlotKind.Gpu, out var current) || current is not GpuPart currentGpu)
            return;

        var currentOffer = priceByPart[current.Id];
        if (currentOffer is null)
            return;

        var currentTotal = selected.Values.Sum(part => priceByPart[part.Id]?.PricePhp ?? 0m);
        var remaining = budget - currentTotal;
        var best = catalog.GetByType<GpuPart>()
            .Select(part => (Part: (Part)part, Offer: priceByPart[part.Id]))
            .Where(item => item.Offer is not null && item.Part.Id != current.Id)
            .Where(item => item.Part is GpuPart gpu && gpu.PerfScore > currentGpu.PerfScore)
            .Where(item => item.Offer!.PricePhp - currentOffer.PricePhp <= remaining)
            .OrderByDescending(item => ((GpuPart)item.Part).PerfScore)
            .FirstOrDefault();

        if (best.Part is not null)
        {
            var candidate = new Dictionary<SlotKind, Part>(selected) { [SlotKind.Gpu] = best.Part };
            if (!HasErrors(compatibility.Evaluate(ToBuild(candidate), catalog)))
                selected[SlotKind.Gpu] = best.Part;
        }
    }

    private Dictionary<SlotKind, Part>? FindCheapestCompatible(
        IReadOnlyList<Part> parts,
        PartCatalog catalog,
        IReadOnlyDictionary<string, PriceOffer?> priceByPart)
    {
        var candidateLists = SelectionOrder.ToDictionary(
            slot => slot,
            slot => parts
                .Where(part => IsPartForSlot(part, slot) && priceByPart[part.Id] is not null)
                .OrderBy(part => priceByPart[part.Id]!.PricePhp)
                .ToArray());
        if (candidateLists.Values.Any(list => list.Length == 0))
            return null;

        Dictionary<SlotKind, Part>? best = null;
        var bestTotal = decimal.MaxValue;
        var partial = new Dictionary<SlotKind, Part>();

        Search(0, 0m);
        return best;

        void Search(int index, decimal subtotal)
        {
            if (subtotal >= bestTotal)
                return;
            if (index == SelectionOrder.Length)
            {
                var results = compatibility.Evaluate(ToBuild(partial), catalog);
                if (results.Any(result => result.Status is RuleStatus.Error or RuleStatus.Waiting))
                    return;
                bestTotal = subtotal;
                best = new Dictionary<SlotKind, Part>(partial);
                return;
            }

            var slot = SelectionOrder[index];
            foreach (var candidate in candidateLists[slot])
            {
                var offer = priceByPart[candidate.Id]!;
                var next = subtotal + offer.PricePhp;
                if (next >= bestTotal)
                    continue;
                partial[slot] = candidate;
                if (!HasErrors(compatibility.Evaluate(ToBuild(partial), catalog)))
                    Search(index + 1, next);
                partial.Remove(slot);
            }
        }
    }

    private IEnumerable<(Part Part, PriceOffer? Offer)> Candidates(
        SlotKind slot,
        IEnumerable<Part> parts,
        IReadOnlyDictionary<string, PriceOffer?> priceByPart,
        IReadOnlyDictionary<SlotKind, Part> selected,
        PartCatalog catalog) =>
        parts.Where(part => IsPartForSlot(part, slot) && priceByPart[part.Id] is not null)
            .Where(part =>
            {
                var proposed = new Dictionary<SlotKind, Part>(selected) { [slot] = part };
                return !HasErrors(compatibility.Evaluate(ToBuild(proposed), catalog));
            })
            .Select(part => (Part: part, Offer: priceByPart[part.Id]));

    private static (Part Part, PriceOffer? Offer)? Choose((Part Part, PriceOffer? Offer)[] candidates, SlotKind slot)
    {
        if (candidates.Length == 0)
            return null;

        var scored = slot is SlotKind.Cpu or SlotKind.Gpu
            ? candidates.Where(candidate => candidate.Part switch
            {
                CpuPart { PerfScore: not null } => true,
                GpuPart { PerfScore: not null } => true,
                _ => false
            }).ToArray()
            : [];

        if (scored.Length > 0)
        {
            return scored.OrderByDescending(candidate => candidate.Part switch
            {
                CpuPart cpu => cpu.PerfScore,
                GpuPart gpu => gpu.PerfScore,
                _ => 0m
            }).ThenBy(candidate => candidate.Offer!.PricePhp).First();
        }

        return candidates.OrderBy(candidate => candidate.Offer!.PricePhp).First();
    }

    private static bool IsPartForSlot(Part part, SlotKind slot) => slot switch
    {
        SlotKind.Cpu => part is CpuPart,
        SlotKind.Motherboard => part is MotherboardPart,
        SlotKind.Memory => part is MemoryPart,
        SlotKind.Gpu => part is GpuPart,
        SlotKind.Storage => part is StoragePart,
        SlotKind.Psu => part is PsuPart,
        SlotKind.Case => part is CasePart,
        SlotKind.Cooler => part is CoolerPart,
        _ => false
    };

    private static Build ToBuild(IReadOnlyDictionary<SlotKind, Part> parts) =>
        new(parts.ToDictionary(pair => pair.Key, pair => (string?)pair.Value.Id));

    private static bool HasErrors(IEnumerable<RuleResult> results) =>
        results.Any(result => result.Status == RuleStatus.Error);

    private static BudgetPlan CreatePlan(
        decimal budget,
        PerformanceUseCase useCase,
        IReadOnlyDictionary<SlotKind, Part> selected,
        IReadOnlyDictionary<string, PriceOffer?> priceByPart,
        decimal total,
        bool overBudget,
        bool complete,
        IReadOnlyList<RuleResult> results,
        string message,
        IReadOnlyDictionary<SlotKind, decimal> allocations)
    {
        var items = SelectionOrder.Where(selected.ContainsKey)
            .Select(slot =>
            {
                var part = selected[slot];
                return new BudgetPlanItem(slot, part, priceByPart[part.Id]!, budget * allocations.GetValueOrDefault(slot));
            }).ToArray();
        return new BudgetPlan(budget, useCase, items, total, overBudget, complete, results, message);
    }
}
