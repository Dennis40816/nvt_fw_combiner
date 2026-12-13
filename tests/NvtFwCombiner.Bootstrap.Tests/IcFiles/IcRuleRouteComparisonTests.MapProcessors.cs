// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks map-bound manifest resolution and complete partial-bank publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Parent layout requests use the same closed command checked against the independent package manifest.</summary>
        [Theory]
        [MemberData(nameof(PartialAbMergeRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void MapBoundManifestResolutionRetainsTheClosedHostCommand(string routeId, string binding, bool includeLdc)
        {
            IcRuleSelection selection = PartialAbMergeRule(Comparison.Products.Catalog, routeId, binding, includeLdc);

            ImmutableDictionary<string, IcResolvedProcessor> resolved =
                IcBuiltInFirmwareRouteCompilation.ResolveMapBoundProcessors(Comparison.Products.Catalog, selection);

            (string run, IcResolvedProcessor actual) = Assert.Single(resolved);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(Comparison.Products.Catalog.Invocations[run]);
            IcResolvedProcessor expected = IcRuleRouteComparisonFixture.ResolveManifestProcessor(declaration);
            IcResolvedManifestInvocation expectedManifest = Assert.IsType<IcResolvedManifestInvocation>(expected.ManifestInvocation);
            IcResolvedManifestInvocation actualManifest = Assert.IsType<IcResolvedManifestInvocation>(actual.ManifestInvocation);
            Assert.Equal((expected.ProcessorId, expected.ToolBindingId, expected.OverlapPolicy),
                (actual.ProcessorId, actual.ToolBindingId, actual.OverlapPolicy));
            Assert.Equal((expectedManifest.ProcessorId, expectedManifest.ToolBindingId, expectedManifest.ToolId,
                    expectedManifest.Tool, expectedManifest.InputMode),
                (actualManifest.ProcessorId, actualManifest.ToolBindingId, actualManifest.ToolId,
                    actualManifest.Tool, actualManifest.InputMode));
            Assert.Equal<string>(expectedManifest.Arguments, actualManifest.Arguments);
            Assert.Null(actual.Protocol);
            Assert.Null(actual.Placement);
            Assert.Empty(actual.WriteSections);
            Assert.Empty(actual.Assertions);
        }

        /// <summary>An invocation outside the closed host catalog remains a typed refusal.</summary>
        [Theory]
        [MemberData(nameof(PartialAbMergeRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void MapBoundManifestResolutionRefusesUnknownHostCommands(string routeId, string binding, bool includeLdc)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection selection = PartialAbMergeRule(catalog, routeId, binding, includeLdc);
            string run = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity).Run!;
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
            catalog = catalog with
            {
                Invocations = catalog.Invocations.SetItem(run, declaration with { InvocationId = "undeclared-host-command" }),
            };

            IcBindingException error = Assert.Throws<IcBindingException>(() =>
                IcBuiltInFirmwareRouteCompilation.ResolveMapBoundProcessors(catalog, selection));

            Assert.Equal(IcFileErrorCode.DanglingReference, error.Error.Code);
            Assert.Equal("manifest.invocation", error.Error.Subject);
            Assert.Equal("undeclared-host-command", error.Error.RelatedSubject);
        }

        /// <summary>A, B and Both materialize equal compositions with identical Application proof outcomes.</summary>
        [Theory]
        [MemberData(nameof(PartialAbReplaceRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialBankPublicationRetainsTheCompleteProductForEveryBankSelection(string routeId, string binding, string banks)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, route.IcId, binding, inventory.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value;

            IcRuleRouteComparisonResult result = Comparison.CompareBankReplace(Comparison.Products.Catalog, Comparison.RouteIdentity(routeId), selection, compareComposition: true);

            Assert.True(result.Status == "PASS", result.Detail);
            Assert.True(result.Compared, result.Detail);
        }
    }
}
