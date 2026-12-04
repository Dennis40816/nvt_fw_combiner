// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the approved nonbank cascade count interval against V2.</summary>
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

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Declared count layouts match V2 plans and receive only their binding-scoped preservation authority.</summary>
        [Theory]
        [MemberData(nameof(CtrlRamDeclaredCascadeCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CtrlRamCascadeCountMatchesV2AndAdmitsPreservation(string ic, int count)
        {
            IcPublishedRoute publication = CtrlRamCascadePublication(Comparison.Products.Catalog, ic);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(publication.RouteId);
            IcBuiltInFirmwareSource source = Comparison.RuntimePinnedSource(identity,
                Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(count));
            IcRuleSelection selection = new IcBuiltInFirmwareRouteCompilation(source)
                .SelectDynamicDeclaration(identity, declaration, facts).Require();
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
                .Require().ResolvePlan(definition.Selector, count);
            BuiltInCtrlRamRoute route = source.ReadCtrlRamRoute(command, selection.Layout.Size.Length!.Value).Require();
            Assert.Equal(identity, route.Identity);
            Assert.NotEqual(declaration.LayoutId, selection.Layout.Id);
            IcRuleInventoryRoute inventory = new(row.RouteId, ic, ExperienceIds.CtrlRamReplace, []);

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, identity, inventory, selection,
                assertCompiled: (request, compiled) =>
                {
                    Assert.Empty(IcMetadataProjector.UnknownIntegrityErrors(selection.Layout));
                    (IcCompiledRulePlan admitted, IcPublishedPlanBinding binding) = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(
                        IcPublishedPlanBinding.Admit(row, declaration, catalog, source.Capture.Capture!.Identity,
                            source.ReadRuntimeAuthority(identity).Require(), request,
                            facts.Except(declaration.Facts).ToImmutableDictionary())).Value;
                    FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[definition.Route.BundleId]
                        .GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion);
                    Assert.True(TryBuildReference(family, definition.Map, checked((int)request.Inputs[0].Length), selection.Facts,
                        out byte[] bytes, out string blocker), blocker);
                    CompiledComposition actual = source.CompileDynamicRequest(identity, declaration, request,
                        IcNumberSelectionTokens.NumberSelectorTopology(count), facts,
                        capturedArtifacts: [new FirmwareArtifactPayload("reference-base", bytes)]).Require();
                    Assert.Equal(IcPublishedPlanBindingKind.Runtime, binding.Kind);
                    Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan),
                        CompiledComposition.FingerprintRulePlan(admitted.Plan));
                    Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan),
                        CompiledComposition.FingerprintRulePlan(actual.Plan));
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
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(row.RouteId);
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

        /// <summary>Count preservation cannot authorize an additional runtime fact, even one repeating its published value.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void CtrlRamCascadeCountRefusesNonCountRuntimeChange(string ic)
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ImmutableDictionary<string, IcFactValue> changes = ImmutableDictionary<string, IcFactValue>.Empty
                .Add("ic-count", IcFactValue.Integer(3))
                .Add("fields.common-fw-version", declaration.Facts["fields.common-fw-version"]);

            IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
                IcRuleSelector.SelectPublished(catalog, row, declaration, changes)).Error;

            Assert.Equal(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), "profile.v2.selection.stale"), error);
        }
    }

    internal static IcPublishedRoute CtrlRamCascadePublication(IcRuleCatalog catalog, string ic)
    {
        return Assert.Single(catalog.PublishedRoutes, row => row.Publication.Axes.IcId == ic &&
            row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && row.Publication.Axes.IcCountVariant == "2-8-ic" &&
            row.Profiles.Length == 1);
    }
}
