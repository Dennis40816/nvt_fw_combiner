// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Characterizes complete projected contracts independently of the existing plan comparison verdict.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Accounts for all selections, requiring complete equality for every component successfully projected.</summary>
        [Fact]
        public void EveryContractSelectionHasFullValuesOrExactMissingFactPins()
        {
            List<ContractRouteObservation> observations = Comparison.ObserveContractSelections();

            Assert.Equal(94, observations.Select(static observation => observation.RouteId).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(115, observations.Count);
            Assert.Contains(observations, static observation => observation.Projection is not null);
            Assert.All(observations, AssertContractObservation);
        }

        /// <summary>
        /// Requires exact declared differences; pins do not certify complete production parity.
        /// </summary>
        [Fact]
        [Trait("Category", "IcContractParityGate")]
        public void ProductionContractParityHasOnlyDeclaredDifferences()
        {
            List<ContractRouteObservation> observations = Comparison.ObserveContractSelections();

            Assert.All(observations, static observation =>
            {
                if (observation.Key is LdcAbWithDpKey or LdcAbWithoutDpWithLdcKey)
                {
                    AssertContractObservation(observation);
                    return;
                }
                Assert.True(observation.Projection is not null, observation.Key + ": BLOCKED: " + observation.Detail);
                IcContractProjectionComparisonResult projection = Assert.IsType<IcContractProjectionComparisonResult>(observation.Projection);
                string[] missing = [.. projection.Blockers.Select(static blocker => blocker.Subject ?? string.Empty).Order(StringComparer.Ordinal)];
                bool generalMerge = observation.RouteId.Contains("-general-merge-", StringComparison.Ordinal);
                string[] expected = generalMerge
                    ? ["OutputNamingRequirement.TokenRequirements[ic].SourceKind", "Provenance.Identity"] : ["Provenance.Identity"];
                Assert.Equal(expected, missing);
                Assert.True(MatchesExpectedDifferences(observation.Key, projection.Differences), observation.Key);
            });
            Assert.Equal(10, observations.Count(static observation =>
                observation.RouteId.Contains("-general-merge-", StringComparison.Ordinal)));
        }
    }

    private List<ContractRouteObservation> ObserveContractSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        ImmutableArray<IcRuleInventoryRoute> routes = IcRuleRouteComparisonFixture.LoadRoutes();
        Dictionary<string, CapabilityRouteIdentity> identities = BuiltInCanonicalCapabilityPolicy.Load().Routes
            .ToDictionary(static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
        List<ContractRouteObservation> observations = [];
        foreach (IcRuleInventoryRoute route in routes)
        {
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                IcRuleRouteComparisonResult result;
                try
                {
                    result = CompareSelection(catalog, identities[route.RouteId], route, selection);
                }
                catch (Exception error) when (error is InvalidDataException or InvalidOperationException or
                    ArgumentException or KeyNotFoundException or OverflowException or IcBindingException)
                {
                    result = new IcRuleRouteComparisonResult("BLOCKED", false, error.GetType().Name + ": " + error.Message);
                }
                ContractRouteObservation observation = new(route, selection, result.Detail, result.Projection);
                observations.Add(observation);
                string disposition = result.Projection is null ? "BLOCKED" :
                    result.Projection.Blockers.IsEmpty && result.Projection.Differences.IsEmpty ? "EQUAL" : "PINNED-OR-DIFFERENT";
                output.WriteLine(observation.Key + " | " + disposition);
                foreach (IcFileError blocker in result.Projection?.Blockers ?? [])
                {
                    output.WriteLine("  MISSING " + blocker.Subject + ": " + blocker.RelatedSubject);
                }
                foreach (PlanDifference difference in result.Projection?.Differences ?? [])
                {
                    output.WriteLine("  DIFF " + difference.Path + ": expected=" + difference.Expected + ", actual=" + difference.Actual);
                }
            }
        }
        foreach (IcFacts ic in catalog.Ics.Values.OrderBy(static ic => ic.SourcePath, StringComparer.Ordinal))
        {
            HashSet<string> used = [.. observations.Where(observation => ic.IcIds.Contains(
                    routes.First(route => route.RouteId == observation.RouteId).IcId, StringComparer.Ordinal))
                .SelectMany(static observation => observation.Projection?.UsedAliases ?? [])];
            IcProjectionIdentityMap readIdentities = new(ic.IdentityAliases);
            foreach (IcReadView view in ic.ReadViews.Values)
            {
                _ = readIdentities.ReadView(view);
            }
            used.UnionWith(readIdentities.Used);
            string[] unused = [.. ic.IdentityAliases.Keys.Except(used, StringComparer.Ordinal).Order(StringComparer.Ordinal)
                .Select(current => ic.IdentityAliases[current] + " -> " + current)];
            output.WriteLine(ic.SourcePath + " UNUSED ALIASES: [" + string.Join(", ", unused) + "]");
            AssertNoUnusedAliases(unused);
        }
        return observations;
    }

    private static void AssertContractObservation(ContractRouteObservation observation)
    {
        if (observation.Projection is not { } projection)
        {
            // Existing route regression tests own exact compile blockers. This
            // is an accounting row, never a full-value comparison or a pass.
            Assert.True(observation.Key is LdcAbWithDpKey or LdcAbWithoutDpWithLdcKey, observation.Key);
            Assert.Equal(LdcAbLegacyBlocker, observation.Detail);
            return;
        }
        string[] expected = NamingProjectionPins(observation.Key, ProjectionPins()[observation.Key]);
        Assert.Equal(expected, projection.Blockers.Select(static blocker => blocker.Subject).Order(StringComparer.Ordinal));
        Assert.All(projection.Blockers, static blocker => Assert.Equal(IcFileErrorCode.MissingFact, blocker.Code));
        Assert.True(MatchesExpectedDifferences(observation.Key, projection.Differences), observation.Key);
    }

    private sealed record ContractRouteObservation(
        IcRuleInventoryRoute Route, IcRuleInventorySelection Selection, string Detail, IcContractProjectionComparisonResult? Projection)
    {
        internal string RouteId => Route.RouteId;
        internal string Key => IcRuleRouteComparisonFixture.SelectionKey(Route, Selection);
    }
}
