// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record BuiltInCtrlRamRoute
{
    // Both sources supply their declared templates; exact lengths precede the largest declared envelope.
    internal static T[] SelectReferenceTemplates<T>(
        IReadOnlyList<T> templates, long referenceLength, Func<T, long?> capacity, Func<T, bool> allowsEnvelope)
    {
        T[] exact = [.. templates.Where(template => capacity(template) == referenceLength)];
        if (exact.Length != 0 || templates.Count == 0)
        {
            return exact;
        }
        long? largest = templates.Max(capacity);
        return [.. templates.Where(template => capacity(template) == largest &&
            referenceLength > largest && allowsEnvelope(template))];
    }

    internal static BuiltInFirmwareSourceRefusal CreateReferenceLengthRefusal(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength, IEnumerable<long> exactLengths)
    {
        string accepted = string.Join(" / ", exactLengths.Distinct().Order().Select(static length => $"0x{length:X}"));
        return new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, "CtrlRam.ReferenceLength")
        {
            CompilationIssues = [new CompositionIssue(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                $"Base firmware BIN length 0x{referenceLength:X} is unsupported for {plan.Profile.IcId} / {plan.Selector.Token} CtrlRAM Replace; accepted exact reference lengths are {accepted}.",
                CompositionSlotIds.ReplaceBase)],
        };
    }
}
