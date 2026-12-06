using System.Text.RegularExpressions;
using PcBuilder.Core.Models;

namespace PcBuilder.Core.Sharing;

public static partial class ShareCodec
{
    private static readonly SlotKind[] SlotOrder =
    [
        SlotKind.Cpu,
        SlotKind.Motherboard,
        SlotKind.Memory,
        SlotKind.Gpu,
        SlotKind.Storage,
        SlotKind.Psu,
        SlotKind.Case,
        SlotKind.Cooler
    ];

    public static string Encode(Build build)
    {
        ArgumentNullException.ThrowIfNull(build);

        var segments = SlotOrder.Select(slot =>
        {
            var id = build.PartIds.GetValueOrDefault(slot);
            if (string.IsNullOrWhiteSpace(id))
                return "-";
            if (!PartIdPattern().IsMatch(id))
                throw new ArgumentException($"Part ID '{id}' cannot be encoded in a share link.", nameof(build));
            return id;
        });

        return string.Join('.', segments);
    }

    public static bool TryDecode(string? code, out Build build)
    {
        build = new Build(SlotOrder.ToDictionary(slot => slot, _ => (string?)null));
        if (string.IsNullOrWhiteSpace(code))
            return false;

        var segments = code.Split('.', StringSplitOptions.None);
        if (segments.Length != SlotOrder.Length)
            return false;

        var partIds = new Dictionary<SlotKind, string?>();
        for (var index = 0; index < SlotOrder.Length; index++)
        {
            var segment = segments[index];
            if (segment == "-")
            {
                partIds[SlotOrder[index]] = null;
                continue;
            }

            if (!PartIdPattern().IsMatch(segment))
                return false;
            partIds[SlotOrder[index]] = segment;
        }

        build = new Build(partIds);
        return true;
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex PartIdPattern();
}
