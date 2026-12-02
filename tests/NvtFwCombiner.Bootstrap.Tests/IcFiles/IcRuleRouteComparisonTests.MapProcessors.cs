// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks map-bound manifest resolution and complete partial-bank publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Parent layout requests use the same closed command checked against the independent package manifest.</summary>
    [Theory]
    [MemberData(nameof(PartialAbMergeRows))]
    public void MapBoundManifestResolutionRetainsTheClosedHostCommand(string routeId, string binding)
    {
        IcRuleSelection selection = PartialAbMergeRule(products.Catalog, routeId, binding);

        ImmutableDictionary<string, IcResolvedProcessor> resolved =
            IcBuiltInFirmwareRouteCompilation.ResolveMapBoundProcessors(products.Catalog, selection);

        (string run, IcResolvedProcessor actual) = Assert.Single(resolved);
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(products.Catalog.Invocations[run]);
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
    [MemberData(nameof(PartialAbMergeRows))]
    public void MapBoundManifestResolutionRefusesUnknownHostCommands(string routeId, string binding)
    {
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection selection = PartialAbMergeRule(catalog, routeId, binding);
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

    /// <summary>A, B and Both all materialize their checked parent and pass the unchanged Application proof.</summary>
    [Theory]
    [MemberData(nameof(PartialAbReplaceRows))]
    public void PartialBankPublicationRetainsTheCompleteProductForEveryBankSelection(string routeId, string binding, string banks)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, route.IcId, binding, inventory.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value;

        IcRuleRouteComparisonResult result = CompareBankReplace(products.Catalog, RouteIdentity(routeId), selection, compareComposition: true);

        Assert.Equal("PASS", result.Status);
        Assert.True(result.Compared, result.Detail);
    }
}
