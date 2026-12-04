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
        (CanonicalCapabilityDisclosure expected, CanonicalCapabilityDisclosure actual, int staticCount, int dynamicCount, _, _) =
            LoadProductionDisclosures();

        Assert.Equal(7, staticCount);
        Assert.Equal(87, dynamicCount);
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

    /// <summary>The NT51950 and NT51951 AB summaries are compiled and equal the complete V2 values.</summary>
    [Fact]
    public void Nt51950AndNt51951AbSummariesEqualCompiledV2()
    {
        (CanonicalCapabilityDisclosure expected, CanonicalCapabilityDisclosure actual, _, _, _, _) = LoadProductionDisclosures();
        CapabilityProfileSummary[] v2 = SelectSummaries(expected);
        CapabilityProfileSummary[] projected = SelectSummaries(actual);

        Assert.Equal(["nt51950-ab-merge", "nt51950-ab-merge-cascade", "nt51951-ab-merge"],
            projected.Select(static summary => summary.ProfileId));
        Assert.All(v2, static summary => Assert.True(summary.CompileSucceeded));
        Assert.Null(IcContractStructuralComparer.FirstDifference(v2, projected, ExperienceIds.AbMerge));

        static CapabilityProfileSummary[] SelectSummaries(CanonicalCapabilityDisclosure disclosure)
        {
            return [.. disclosure.GetProfileSummaries(ExperienceIds.AbMerge)
                .Where(static summary => summary.IcId is "NT51950" or "NT51951")];
        }
    }

    private (CanonicalCapabilityDisclosure Expected, CanonicalCapabilityDisclosure Actual, int StaticCount, int DynamicCount,
        CanonicalCapabilityDefinition[] Definitions, CanonicalDynamicCapabilityDefinition[] DynamicDefinitions) LoadProductionDisclosures()
    {
        BuiltInFirmwareCatalogBindings bindings = fixture.Ic.CreateCatalogBindings().Require();
        CanonicalCapabilityDisclosure? expected = null;
        CanonicalCapabilityDisclosure? actual = null;
        int staticCount = 0;
        int dynamicCount = 0;
        CanonicalCapabilityDefinition[] staticDefinitions = [];
        CanonicalDynamicCapabilityDefinition[] publishedDynamicDefinitions = [];
        CanonicalCapabilityCatalogSource source = new(bindings.LoadPolicy, bindings.IsDynamicRoute,
            bindings.ResolveCompiledRoute, bindings.CreateDynamicRouteResolver, (definitions, dynamicDefinitions) =>
            {
                staticCount = definitions.Count;
                dynamicCount = dynamicDefinitions.Count;
                staticDefinitions = [.. definitions];
                publishedDynamicDefinitions = [.. dynamicDefinitions];
                expected = fixture.V2.CreateCapabilityDisclosure(definitions, dynamicDefinitions).Require();
                actual = bindings.LoadDisclosure(definitions, dynamicDefinitions);
                return actual;
            }, bindings.LoadFullImageMetadataPlans, bindings.PreloadDependencies);

        CapabilityCatalogLoadResult result = source.Load(CancellationToken.None);

        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(static issue => issue.Code)));
        Assert.NotNull(result.Candidate);
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        return (expected, actual, staticCount, dynamicCount, staticDefinitions, publishedDynamicDefinitions);
    }
}
