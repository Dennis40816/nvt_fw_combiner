// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises disclosure with the exact inputs materialized by the production catalog.</summary>
public sealed partial class IcBuiltInFirmwareMetadataTests
{
    /// <summary>All eleven ICs retain every V2 summary member, number choice, family and DP perspective.</summary>
    [Fact]
    public void EveryDisclosureValueEqualsV2ThroughProductionCatalogInputs()
    {
        BuiltInFirmwareCatalogBindings bindings = fixture.Ic.CreateCatalogBindings().Require();
        CanonicalCapabilityDisclosure? expected = null;
        CanonicalCapabilityDisclosure? actual = null;
        int staticCount = 0;
        int dynamicCount = 0;
        CanonicalCapabilityCatalogSource source = new(bindings.LoadPolicy, bindings.IsDynamicRoute,
            bindings.ResolveCompiledRoute, bindings.CreateDynamicRouteResolver, (definitions, dynamicDefinitions) =>
            {
                staticCount = definitions.Count;
                dynamicCount = dynamicDefinitions.Count;
                expected = fixture.V2.CreateCapabilityDisclosure(definitions, dynamicDefinitions).Require();
                actual = bindings.LoadDisclosure(definitions, dynamicDefinitions);
                return actual;
            }, bindings.LoadFullImageMetadataPlans, bindings.PreloadDependencies);

        CapabilityCatalogLoadResult result = source.Load(CancellationToken.None);

        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(static issue => issue.Code)));
        Assert.NotNull(result.Candidate);
        Assert.Equal(7, staticCount);
        Assert.Equal(87, dynamicCount);
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        string[] workflows = [ExperienceIds.StandardMerge, ExperienceIds.AbMerge];
        Assert.All(workflows, workflow => Assert.Null(IcContractStructuralComparer.FirstDifference(
            expected.GetProfileSummaries(workflow), actual.GetProfileSummaries(workflow), workflow)));
        string[] icIds = [.. expected.GetProfileSummaries(ExperienceIds.StandardMerge)
            .Select(static summary => summary.IcId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Assert.Equal(11, icIds.Length);
        Assert.Equal(17, workflows.Sum(workflow => actual.GetProfileSummaries(workflow).Count));
        Assert.All(icIds, icId =>
        {
            Assert.Equal(expected.GetNumberChoices(icId), actual.GetNumberChoices(icId));
            Assert.Equal(expected.GetFamilySummary(icId), actual.GetFamilySummary(icId));
            Assert.Equal(expected.IsDpPerspectiveIc(icId), actual.IsDpPerspectiveIc(icId));
        });
    }
}
