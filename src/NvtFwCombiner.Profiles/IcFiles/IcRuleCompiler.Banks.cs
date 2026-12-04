// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private static void AdmitBankLayout(IcRuleSelection selection)
    {
        if (selection.Plan.Kind is not (ExperienceIds.CtrlRamReplace or ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.GeneralMerge))
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, selection.Plan.Kind);
        }

        if (!selection.Layout.BankProcessing.IsEmpty || selection.Layout.Recompute is not null)
        {
            // The V2 bank owner needs captured reference bytes and exact trusted
            // parent definitions. A lengths-only request cannot discharge that
            // admission, and an empty Replace plan must never imply success.
            throw BankError(selection, IcFileErrorCode.MissingFact,
                "bank-processing: verified reference bytes and trusted bank-local compilation are required");
        }

        if (selection.Layout.Banks.IsEmpty)
        {
            RequireRegions(selection, selection.Layout.RegionIssues);
            return;
        }

        if (selection.Plan.Kind != ExperienceIds.AbMerge || selection.Plan.Initial.Kind != IcInitialKind.Blank)
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "bank-processing");
        }

        IcLayout layout = selection.Layout;
        Dictionary<string, IcRegion> views = new(StringComparer.Ordinal);
        foreach (IcBank bank in layout.Banks)
        {
            if (!layout.Regions.TryGetValue(bank.Id, out IcRegion? region) || region.Origin != "map" ||
                region.Range.Start != bank.Start || region.Parent is null || !views.TryAdd(bank.Id, region))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, bank.Id);
            }
        }

        AdmitBankViews(selection, views);
    }

    private static void AdmitBankViews(IcRuleSelection selection, Dictionary<string, IcRegion> views)
    {
        IcLayout layout = selection.Layout;
        IcRegion first = views.Values.First();
        if (!layout.Regions.TryGetValue(first.Parent!, out IcRegion? root) ||
            views.Values.Any(view => view.Parent != root.Id || view.Space != root.Space))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "banks");
        }

        long capacity = layout.Size.Length ?? throw BankError(selection, IcFileErrorCode.MissingFact, "bank-layout-size");
        // Facets explain partition diagnostics only. Preserve every original
        // parent, cycle and capacity invariant before lifting their children.
        ImmutableArray<IcFileError> declaredIssues = RegionChecks.Check(layout.Id, capacity,
            [.. layout.Regions.Values.Where(static region => region.Origin == "map")
                .Select(static region => new ResolvedRegion(region.Id, region.Range, region.Parent, region.Mark))]);
        RequireRegions(selection, [.. declaredIssues.Where(static issue => issue.Code is not
            (IcFileErrorCode.RegionPartitionDiscontinuity or IcFileErrorCode.RegionPartitionIncomplete))]);

        // IcLayout retains the named views. Only the physical projection enters
        // FirmwareRegionGraph: remove each facet and lift its children to the
        // facet's declared parent. No source range or Domain rule is changed.
        ResolvedRegion[] physical = [.. layout.Regions.Values
            .Where(region => region.Origin == "map" && !views.ContainsKey(region.Id))
            .Select(region => new ResolvedRegion(region.Id, region.Range,
                region.Parent is { } parent && views.TryGetValue(parent, out IcRegion? view)
                    ? view.Parent : region.Parent, region.Mark))];
        RequireRegions(selection, RegionChecks.Check(layout.Id, capacity, physical));

        ResolvedRegion[] children = [.. physical.Where(region => region.ParentId == root.Id)];
        foreach (IcRegion view in views.Values)
        {
            // Validate each view's physical coverage in bank-local coordinates
            // through the same partition owner, including a one-byte overrun.
            ResolvedRegion[] parts = [.. children.Where(region => region.Range.Overlaps(view.Range))
                .Select(region => new ResolvedRegion(region.Id,
                    new ByteRange(checked(region.Range.Start - view.Range.Start), region.Range.Length), null, region.Mark))];
            RequireRegions(selection, RegionChecks.Check(view.Id, view.Range.Length, parts));
        }

        // A container tail may sit outside the declared banks (desay). Banks
        // and that physical tail must still form one exact, disjoint partition.
        ResolvedRegion[] bankPartition = [.. views.Values.Select(view => new ResolvedRegion(view.Id,
                new ByteRange(checked(view.Range.Start - root.Range.Start), view.Range.Length), null, view.Mark)),
            .. children.Where(region => !views.Values.Any(view => view.Range.Contains(region.Range)))
                .Select(region => new ResolvedRegion(region.Id,
                    new ByteRange(checked(region.Range.Start - root.Range.Start), region.Range.Length), null, region.Mark))];
        RequireRegions(selection, RegionChecks.Check(root.Id, root.Range.Length, bankPartition));
    }

    private static void RequireRegions(IcRuleSelection selection, ImmutableArray<IcFileError> issues)
    {
        if (!issues.IsEmpty)
        {
            throw new IcBindingException(issues[0] with { RelatedSubject = selection.Layout.Id });
        }
    }

    private static IcBindingException BankError(IcRuleSelection selection, IcFileErrorCode code, string subject)
    {
        return new IcBindingException(new IcFileError(code, selection.Plan.Mark, subject));
    }
}
