// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public ImmutableArray<RuleRunIntegrityObservation> ReadFinalIntegrity(RuleRunHandle handle, ReadOnlyMemory<byte> finalBytes)
    {
        return handle is not IcRunHandle { Saved: not null } authority
            ? throw new ArgumentException("Final user-rule checks require a bound saved rule.", nameof(handle))
            : [.. authority.Selection.Layout.Checks.Select(check => ObserveIntegrity(check, finalBytes))];
    }

    private static RuleRunIntegrityObservation ObserveIntegrity(IcCheck check, ReadOnlyMemory<byte> bytes)
    {
        if (check.CoverageUnknown || check.Covers.IsEmpty || check.StoredAt.Space != CompositionAddressSpaceIds.OutputImage ||
            check.Covers.Any(static range => range.Space != CompositionAddressSpaceIds.OutputImage))
        {
            return new(check.Id, RuleRunIntegrityObservationKind.Unsupported, "rule.saved.integrity-unsupported", [], []);
        }
        bool readable = check.StoredAt.Range.EndExclusive <= bytes.Length &&
            check.Covers.All(range => range.Range.EndExclusive <= bytes.Length);
        using MemoryStream covered = new();
        if (readable)
        {
            foreach (IcAddressedRange range in check.Covers)
            {
                covered.Write(bytes.Span.Slice(checked((int)range.Range.Start), checked((int)range.Range.Length)));
            }
        }
        VendorFooterCalculationResult result = VendorFooterCalculator.Calculate(check.Algorithm, covered.ToArray());
        return !result.Succeeded
            ? new(check.Id, RuleRunIntegrityObservationKind.Unsupported, "rule.saved.integrity-algorithm-unsupported", [], [])
            : readable
            ? new(check.Id, RuleRunIntegrityObservationKind.Calculated, null,
                [.. bytes.Span.Slice(checked((int)check.StoredAt.Range.Start), checked((int)check.StoredAt.Range.Length))],
                [.. result.FullResult])
            : new(check.Id, RuleRunIntegrityObservationKind.Unreadable, "rule.saved.integrity-unreadable", [], []);
    }
}
