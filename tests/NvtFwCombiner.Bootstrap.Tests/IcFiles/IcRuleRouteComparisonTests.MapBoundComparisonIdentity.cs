// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares exact map and input-selection identity with the existing difference pins.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private string MapBoundComparisonKey(CapabilityRouteIdentity identity, CompiledComposition actual)
    {
        IcCompilationIdentity source = Assert.IsType<IcCompilationIdentity>(actual.V2Details.Provenance.IcIdentity);
        IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), candidate => candidate.RouteId == identity.RouteId);
        string[] slots = [.. actual.V2Details.InputContract.Slots.Select(static slot => slot.SlotId)];
        IcRuleInventorySelection selection = Assert.Single(inventory.Selections, candidate =>
            candidate.Binding == source.BindingId && candidate.Layout == source.LayoutId && candidate.Plan == source.PlanId &&
            IcContractProjector.MatchesMapInputSelection(Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                products.Catalog, identity.IcId, candidate.Binding, candidate.Facts)).Value, slots, out _));
        return IcRuleRouteComparisonFixture.SelectionKey(inventory, selection);
    }
}
