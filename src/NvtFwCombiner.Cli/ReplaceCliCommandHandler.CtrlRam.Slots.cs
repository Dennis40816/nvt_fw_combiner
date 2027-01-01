using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static List<CtrlRamSlotArgument>? ParseCtrlRamSlotArguments(
        ParsedCliOptions options,
        TextWriter error)
    {
        List<string> values = options.GetValues("--ctrlram");
        if (values.Count == 0)
        {
            error.WriteLine("error: at least one --ctrlram <slot-id=path> value is required for real IC DP/CtrlRAM Replace");
            return null;
        }

        var parsed = new List<CtrlRamSlotArgument>(values.Count);
        foreach (string value in values)
        {
            if (!CliOptionParser.TrySplitAssignment(value, out string token, out string path) ||
                token.Length == 0 || path.Length == 0)
            {
                error.WriteLine(
                    $"error: real IC DP/CtrlRAM Replace expects --ctrlram <slot-id=path>; example: --ctrlram {CompositionAddressSpaceIds.DynamicCtrlRamReplacementPrefix}vn=C:\\path\\vn.bin");
                return null;
            }

            parsed.Add(new(token, path));
        }

        return parsed;
    }

    private static Dictionary<string, string>? CreateCtrlRamSlotPaths(
        ICtrlRamAuthoring authoring,
        string icId,
        string icNumber,
        string basePath,
        ReadOnlyMemory<byte> acceptedBaseBytes,
        IReadOnlyList<CtrlRamSlotArgument> arguments,
        TextWriter error)
    {
        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath,
        };
        var slotsByToken = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<ReplaceInputSlot> discovered;
        try
        {
            discovered = authoring.GetDiscoveryDisplayFromAcceptedBase(icId, icNumber, acceptedBaseBytes).InputSlots;
        }
        catch (ArgumentException)
        {
            // Discovery rejected the request. Preparation of the base alone reports why.
            return slotPaths;
        }
        foreach (ReplaceInputSlot slot in discovered)
        {
            slotsByToken[slot.SlotId] = slot.SlotId;
            if (!string.IsNullOrWhiteSpace(slot.RegionId))
            {
                slotsByToken[slot.RegionId] = slot.SlotId;
            }
        }

        // No slots means the base was not accepted. Preparation of the base alone reports why.
        if (slotsByToken.Count == 0)
        {
            return slotPaths;
        }

        foreach (CtrlRamSlotArgument argument in arguments)
        {
            if (!slotsByToken.TryGetValue(argument.Token, out string? slotId))
            {
                error.WriteLine($"error: unknown CtrlRAM slot '{argument.Token}' for {icId} / {icNumber}");
                IEnumerable<string> ids = slotsByToken.Values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
                error.WriteLine($"available slots: {string.Join(", ", ids)}");
                return null;
            }

            if (!slotPaths.TryAdd(slotId, Path.GetFullPath(argument.Path)))
            {
                error.WriteLine($"error: duplicate CtrlRAM slot '{slotId}'");
                return null;
            }
        }

        return slotPaths;
    }

    private sealed record CtrlRamSlotArgument(string Token, string Path);
}
