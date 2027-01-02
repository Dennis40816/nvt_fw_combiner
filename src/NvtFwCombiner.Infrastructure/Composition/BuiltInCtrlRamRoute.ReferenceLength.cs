// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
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

    // Asks the selection above whether a reference longer than every template is accepted. Above the
    // largest capacity the selection no longer depends on the length, so one byte longer stands for all.
    internal static bool AcceptsLongerReference<T>(
        IReadOnlyList<T> templates, Func<T, long?> capacity, Func<T, bool> allowsEnvelope)
    {
        return templates.Max(capacity) is long largest && largest < long.MaxValue &&
            SelectReferenceTemplates(templates, largest + 1, capacity, allowsEnvelope).Length == 1;
    }

    // The typed set is carried only when it is the complete set of accepted lengths. A route that accepts
    // longer references (AcceptsLongerReference) has no complete set, and a capacity declared twice is
    // refused as ambiguous.
    internal static BuiltInFirmwareSourceRefusal CreateReferenceLengthRefusal(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength, IEnumerable<long> exactLengths,
        bool referenceEnvelope)
    {
        long[] capacities = [.. exactLengths];
        ImmutableArray<long> allowed = [.. capacities.Distinct().Order()];
        string accepted = InputLengthText.FormatCapacities(allowed);
        CompositionIssue issue = new(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
            $"Base firmware BIN length 0x{referenceLength:X} is unsupported for {plan.Profile.IcId} / {plan.Selector.Token} DP/CtrlRAM Replace; accepted exact reference lengths are {accepted}.",
            CompositionSlotIds.ReplaceBase);
        bool completeSet = !referenceEnvelope && !allowed.IsEmpty && allowed.Length == capacities.Length &&
            !allowed.Contains(referenceLength);
        return new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, "CtrlRam.ReferenceLength")
        {
            CompilationIssues = [issue],
            ReferenceLength = completeSet ? new BuiltInReferenceLengthRefusal(issue, allowed) : null,
        };
    }
}
