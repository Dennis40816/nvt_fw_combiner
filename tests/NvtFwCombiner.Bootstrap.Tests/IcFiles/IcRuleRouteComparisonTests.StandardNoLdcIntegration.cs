// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks every published Standard template after integrating the NT51951 whole-file overlay.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates existing published Standard selections without adding an NT51951 LDC selection.</summary>
    public static TheoryData<string, int> StandardNoLdcIntegrationCases()
    {
        TheoryData<string, int> cases = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes()
            .Where(static route => route.Workflow.StartsWith(ExperienceIds.StandardMerge, StringComparison.Ordinal)))
        {
            for (int index = 0; index < route.Selections.Length; index++)
            {
                cases.Add(route.RouteId, index);
            }
        }
        return cases;
    }

    /// <summary>Retains complete plans, write authority and synthetic transport bytes against the unchanged V2 source.</summary>
    [Theory]
    [MemberData(nameof(StandardNoLdcIntegrationCases))]
    public void StandardNoLdcIntegrationRetainsEveryPublishedPlanAndSyntheticOutput(string routeId, int selectionIndex)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[selectionIndex];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
        CapabilityRouteIdentity identity = Assert.Single(products.Policy.Routes,
            row => row.Identity.RouteId == routeId).Identity;
        CompiledComposition expected = CompileSelectedStandard(identity, selection);
        IcRuleCompileRequest request = new([.. expected.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);

        IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(products.Catalog, selection, request)).Value;

        Assert.Equal(declaration.V2PlanFingerprint, CompiledComposition.FingerprintRulePlan(expected.Plan));
        Assert.Equal(declaration.V2PlanFingerprint, CompiledComposition.FingerprintRulePlan(actual.Plan));
        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
        Assert.Empty(CompareNeutralExecution(TransportPlan(expected.Plan), TransportPlan(actual.Plan)));
        output.WriteLine($"{routeId} | selection={selectionIndex} | complete plan/write ranges and synthetic transport bytes equal; not Golden");
    }
}
