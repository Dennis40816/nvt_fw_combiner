// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks declared nonbank cascade counts against V2 without granting integrity authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Every requested Perfect-family count has its own complete plan comparison.</summary>
    public static TheoryData<string, int> CtrlRamDeclaredCascadeCounts()
    {
        TheoryData<string, int> cases = [];
        string[] ics = ["NT51919", "NT51929", "NT51932"];
        foreach (string ic in ics)
        {
            for (int count = 3; count <= 8; count++)
            {
                cases.Add(ic, count);
            }
        }
        return cases;
    }

    /// <summary>Declared count layouts match V2 plans while runtime admission retains the complete integrity refusal.</summary>
    [Theory]
    [MemberData(nameof(CtrlRamDeclaredCascadeCounts))]
    public void CtrlRamCascadeCountMatchesV2AndRetainsIntegrityRefusal(string ic, int count)
    {
        IcPublishedRoute publication = CtrlRamCascadePublication(products.Catalog, ic);
        CapabilityRouteIdentity identity = RouteIdentity(publication.RouteId);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(count));
        IcRuleSelection selection = new IcBuiltInFirmwareRouteCompilation(source)
            .SelectDynamicDeclaration(identity, declaration, facts).Require();
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
            .Require().ResolvePlan(definition.Selector, count);
        BuiltInCtrlRamRoute route = source.ReadCtrlRamRoute(command, selection.Layout.Size.Length!.Value).Require();
        Assert.Equal(identity, route.Identity);
        Assert.NotEqual(declaration.LayoutId, selection.Layout.Id);
        IcRuleInventoryRoute inventory = new(row.RouteId, ic, ExperienceIds.CtrlRamReplace, []);

        IcRuleRouteComparisonResult comparison = CompareCtrlRam(catalog, identity, inventory, selection,
            assertCompiled: (request, _) =>
            {
                IcFileError expected = Assert.Single(IcMetadataProjector.UnknownIntegrityErrors(selection.Layout));
                IcFileError admitted = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                    IcPublishedPlanBinding.Admit(row, declaration, catalog, source.Capture.Capture!.Identity,
                        source.ReadRuntimeAuthority(identity).Require(), request,
                        facts.Except(declaration.Facts).ToImmutableDictionary())).Error;
                BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                    source.CompileDynamicRequest(identity, declaration, request,
                        IcNumberSelectionTokens.NumberSelectorTopology(count), facts)).Refusal;
                Assert.Equal(expected, admitted);
                Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
                    expected.Subject!, expected), actual);
            });

        Assert.True(comparison.Compared, comparison.Detail);
        Assert.Equal("PASS", comparison.Status);
    }

    /// <summary>Count nine remains outside the declared binding and retains its complete typed refusal.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void CtrlRamCascadeCountNineRetainsDeclaredRangeRefusal(string ic)
    {
        IcBuiltInFirmwareSource source = products.DynamicSource;
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
        CapabilityRouteIdentity identity = RouteIdentity(row.RouteId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(9));
        IcFileError expected = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
            IcRuleSelector.Select(catalog, ic, declaration.BindingId, facts)).Error;

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<IcRuleSelection>.Refused>(
            new IcBuiltInFirmwareRouteCompilation(source).SelectDynamicDeclaration(identity, declaration, facts)).Refusal;

        Assert.Equal(IcFileErrorCode.NoVariant, expected.Code);
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            expected.Subject ?? "Dynamic.Compilation", expected), actual);
    }

    private static IcPublishedRoute CtrlRamCascadePublication(IcRuleCatalog catalog, string ic)
    {
        return Assert.Single(catalog.PublishedRoutes, row => row.Publication.Axes.IcId == ic &&
            row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && row.Publication.Axes.IcCountVariant == "2-8-ic" &&
            row.Profiles.Length == 1);
    }
}
