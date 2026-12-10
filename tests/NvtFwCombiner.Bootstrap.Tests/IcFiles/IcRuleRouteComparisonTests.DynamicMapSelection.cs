// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares declaration-driven map selection without running an executor.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Retains every Standard member exposed by the canonical route inventory.</summary>
    public static TheoryData<string> StandardMapSelectionMembers()
    {
        TheoryData<string> cases = [];
        foreach (string icId in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route => route.Workflow == ExperienceIds.StandardMerge)
            .Select(static route => route.IcId).Distinct(StringComparer.Ordinal))
        {
            cases.Add(icId);
        }
        return cases;
    }

    /// <summary>Tests an absent source and a noncanonical positive length for every Standard member.</summary>
    public static TheoryData<string, long?> StandardSourceEnvelopeRequests()
    {
        TheoryData<string, long?> cases = [];
        foreach (string icId in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route => route.Workflow == ExperienceIds.StandardMerge)
            .Select(static route => route.IcId).Distinct(StringComparer.Ordinal))
        {
            cases.Add(icId, null);
            cases.Add(icId, 1);
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Capacities and the version-artifact prerequisite come from the same declared facts as V2.</summary>
        [Theory]
        [MemberData(nameof(StandardMapSelectionMembers), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void MapCapacitiesAndPrerequisiteMatchV2(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            ICanonicalDynamicCompilationAdapter expected = new BuiltInV2DynamicCompilationAdapter();
            ICanonicalDynamicCompilationAdapter actual = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            IReadOnlyList<long> expectedCapacities = expected.GetMapCapacities(icId, ExperienceIds.StandardMerge, out IReadOnlyList<CompositionIssue> expectedIssues);
            IReadOnlyList<long> actualCapacities = actual.GetMapCapacities(icId, ExperienceIds.StandardMerge, out IReadOnlyList<CompositionIssue> actualIssues);

            Assert.Equal(icId switch { "NT51950" => [0x40000L], "NT51951" => [0x80000L], _ => expectedCapacities }, actualCapacities);
            Assert.Equal(expectedIssues.Select(static issue => issue.Code), actualIssues.Select(static issue => issue.Code));
            Assert.Equal(expected.GetMapSelectionPrerequisite(icId, ExperienceIds.StandardMerge),
                actual.GetMapSelectionPrerequisite(icId, ExperienceIds.StandardMerge));
        }

        /// <summary>A missing or noncanonical source uses only the explicitly declared template.</summary>
        [Theory]
        [MemberData(nameof(StandardSourceEnvelopeRequests), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void SourceEnvelopeSelectionMatchesV2(string icId, long? sourceLength)
        {
            ArgumentNullException.ThrowIfNull(icId);
            ICanonicalDynamicCompilationAdapter expected = new BuiltInV2DynamicCompilationAdapter();
            ICanonicalDynamicCompilationAdapter actual = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            bool expectedFound = expected.TryGetSourceEnvelopeMapVariant(icId, ExperienceIds.StandardMerge, sourceLength,
                out string? expectedMap, out IReadOnlyList<CompositionIssue> expectedIssues);
            bool actualFound = actual.TryGetSourceEnvelopeMapVariant(icId, ExperienceIds.StandardMerge, sourceLength,
                out string? actualMap, out IReadOnlyList<CompositionIssue> actualIssues);

            Assert.Equal(expectedFound, actualFound);
            Assert.Equal(icId == "NT51951" ? "nt51951-standard-merge-512k" : expectedMap, actualMap);
            Assert.Equal(expectedIssues.Select(static issue => issue.Code), actualIssues.Select(static issue => issue.Code));
        }
    }
}
