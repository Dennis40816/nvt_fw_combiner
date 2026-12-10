// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // Preserve the complete view diagnostics after the compiler rejects a source envelope.
    internal static CompositionIssue[] SourceEnvelopeViewIssues(
        IcRuleSelection selection, ImmutableArray<IcResolvedInput> inputs)
    {
        if (selection.Layout.SourceEnvelope is not { } envelope || selection.Contract is not { } contract)
        {
            return [];
        }

        IcResolvedInput source = inputs.First(input => input.SlotId == envelope.Binding.SourceSlotId);
        AddressSpace inputSpace = new(source.BindingId, source.Length, AddressSpaceMutability.Immutable);
        long outputLength = IcSourceContracts.UsesCapacityFreeStandardMerge(selection)
            ? IcRuleInputGeometry.LongestCapturedInputLength(selection, inputs) : source.Length;
        AddressSpace outputSpace = new(CompositionAddressSpaceIds.OutputImage, outputLength, AddressSpaceMutability.Mutable);
        IcProjectionIdentityMap identities = new(selection.Ic.IdentityAliases);
        List<CompositionIssue> issues = [];
        foreach (IcPhysicalView view in contract.Views.Where(view =>
                     view.Space == outputSpace.AddressSpaceId || view.Space == inputSpace.AddressSpaceId))
        {
            if (view.Range is IcEndpoint.Region { Offset: 0, Length: null } root && root.RegionId == envelope.Binding.RootRegionId)
            {
                continue;
            }

            AddressSpace space = view.Space == outputSpace.AddressSpaceId ? outputSpace : inputSpace;
            if (V2CompositionPlanCompiler.ViewRangeIssue(identities.Identity(view.Id), space,
                    IcSourceContracts.SourceReadRange(selection, view.Space,
                        IcRuleRanges.Resolve(selection.Layout, view.Range).Range, source.Length)) is { } issue)
            {
                issues.Add(issue);
            }
        }

        return issues.Count == 0 ? [] : [.. V2CompositionPlanCompileResult.Failed(issues).Issues];
    }
}
