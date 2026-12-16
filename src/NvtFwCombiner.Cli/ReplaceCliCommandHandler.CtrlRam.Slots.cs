using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static bool TryParseCtrlRamSlotArguments(
        ParsedCliOptions options,
        TextWriter error,
        [NotNullWhen(true)] out IReadOnlyList<CtrlRamSlotArgument>? arguments)
    {
        List<string> values = options.GetValues("--ctrlram");
        if (values.Count == 0)
        {
            error.WriteLine("error: at least one --ctrlram <slot-id=path> value is required for real IC DP/CtrlRAM Replace");
            arguments = null;
            return false;
        }

        var parsed = new List<CtrlRamSlotArgument>(values.Count);
        foreach (string value in values)
        {
            if (!CliOptionParser.TrySplitAssignment(value, out string token, out string path) ||
                token.Length == 0 || path.Length == 0)
            {
                error.WriteLine(
                    $"error: real IC DP/CtrlRAM Replace expects --ctrlram <slot-id=path>; example: --ctrlram {CompositionAddressSpaceIds.DynamicCtrlRamReplacementPrefix}vn=C:\\path\\vn.bin");
                arguments = null;
                return false;
            }

            parsed.Add(new(token, path));
        }

        arguments = parsed;
        return true;
    }

    private static bool TryCreateCtrlRamSlotPaths(
        ICtrlRamAuthoring authoring,
        string icId,
        string icNumber,
        string basePath,
        ReadOnlyMemory<byte> acceptedBaseBytes,
        IReadOnlyList<CtrlRamSlotArgument> arguments,
        TextWriter error,
        [NotNullWhen(true)] out Dictionary<string, string>? slotPaths)
    {
        slotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath,
        };
        var slotsByToken = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (ReplaceInputSlot slot in authoring.GetDiscoveryDisplayFromAcceptedBase(icId, icNumber, acceptedBaseBytes).InputSlots)
        {
            slotsByToken[slot.SlotId] = slot.SlotId;
            if (!string.IsNullOrWhiteSpace(slot.RegionId))
            {
                slotsByToken[slot.RegionId] = slot.SlotId;
            }
        }

        if (slotsByToken.Count == 0)
        {
            error.WriteLine($"error: no CtrlRAM replacement slots are available for {icId} / {icNumber}");
            slotPaths = null;
            return false;
        }

        foreach (CtrlRamSlotArgument argument in arguments)
        {
            if (!slotsByToken.TryGetValue(argument.Token, out string? slotId))
            {
                error.WriteLine($"error: unknown CtrlRAM slot '{argument.Token}' for {icId} / {icNumber}");
                IEnumerable<string> ids = slotsByToken.Values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
                error.WriteLine($"available slots: {string.Join(", ", ids)}");
                slotPaths = null;
                return false;
            }

            if (!slotPaths.TryAdd(slotId, Path.GetFullPath(argument.Path)))
            {
                error.WriteLine($"error: duplicate CtrlRAM slot '{slotId}'");
                slotPaths = null;
                return false;
            }
        }

        return true;
    }

    private sealed record CtrlRamSlotArgument(string Token, string Path);
}
