// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<IcCompilationIdentity> ProjectIdentity(IcRuleSelection selection,
        string memberId, string receiptSha256, IcTreeSourceIdentity tree,
        IReadOnlyDictionary<string, string> fileHashes, IReadOnlyDictionary<string, string> unitHashes)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(fileHashes);
        ArgumentNullException.ThrowIfNull(unitHashes);
        if (!selection.Ic.IcIds.Contains(memberId, StringComparer.Ordinal) ||
            !selection.Binding.IcRefs.Contains(memberId, StringComparer.Ordinal))
        {
            return Missing<IcCompilationIdentity>(selection, "Provenance.Ic.MemberId", "member must be explicitly declared");
        }
        if (!fileHashes.TryGetValue(selection.Ic.SourcePath, out string? sourceH1))
        {
            return Missing<IcCompilationIdentity>(selection, "Provenance.Ic.SourceH1", "admitted document H1 is required");
        }
        if (!unitHashes.TryGetValue(memberId, out string? unitH3))
        {
            return Missing<IcCompilationIdentity>(selection, "Provenance.Ic.UnitH3", "admitted per-IC closure is required");
        }
        IcPlanBinding[] links = [.. selection.Binding.Plans.Where(link => link.LayoutId == selection.Layout.Id &&
            link.PlanId == selection.Plan.Id && link.NamingId == selection.Naming.Id)];
        if (links.Length != 1)
        {
            return Missing<IcCompilationIdentity>(selection, "Provenance.Ic.Selection", "one exact binding/plan/naming link is required");
        }
        return Capture(selection, () => new IcFileResult<IcCompilationIdentity>.Success(new IcCompilationIdentity(
            receiptSha256, tree, selection.Ic.SourcePath, sourceH1, selection.Binding.Id,
            selection.Binding.RuleId, selection.Plan.Id, selection.Naming.Id, unitH3, selection.Layout.Id, memberId)));
    }
}
