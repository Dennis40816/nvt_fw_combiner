// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Accounts for every published route without confusing plan parity with runtime admission.</summary>
public sealed class IcRuntimeSourceTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>Bindings retain the complete canonical policy, independently of IC source admission.</summary>
    [Fact]
    public void AvailableBindingsRetainTheWholeV2Policy()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        BuiltInFirmwareCatalogBindings actual = source.CreateCatalogBindings().Require();
        BuiltInFirmwareCatalogBindings expected = new V2BuiltInFirmwareSource().CreateCatalogBindings().Require();

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.LoadPolicy(), actual.LoadPolicy(), "Policy"));
        _ = Assert.IsType<ICanonicalDynamicCompilationAdapter>(source.CreateDynamicCompiler().Require(), exactMatch: false);
    }

    /// <summary>Ten static products publish; the 84 undeclared dynamic products retain their exact typed refusal.</summary>
    [Fact]
    public void AllPublishedRoutesPinTenStaticProductsAndEightyFourDynamicRefusals()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = ObserveRefusals(source);

        Assert.Equal(94, fixture.Policy.Routes.Count);
        Assert.Equal(10, fixture.Policy.Routes.Count - refusals.Length);
        Assert.Equal(84, refusals.Length);
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
        Assert.Equal(74, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(10, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.DoesNotContain(refusals, static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.ProjectionRejected);
    }

    /// <summary>The one-argument source refuses each missing selection without rejecting its bindings.</summary>
    [Fact]
    public void MissingPublicationSelectionsRetainWholeTypedRefusals()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, []);
        CapabilityRouteIdentity identity = fixture.Policy.Routes[0].Identity;
        IcCatalogRouteAxes axes = new(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant);
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            $"Routes[{identity.RouteId}].IcSelections.MissingSelection")
        {
            CatalogIssue = new IcCatalogIssue(IcCatalogIssueCode.MissingSelection, axes),
        };

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<
            BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused>(source.ReadRuntimeSelections(identity)).Refusal;

        Assert.Equal(expected, actual);
        _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available>(source.CreateCatalogBindings());
    }

    /// <summary>A changed selection identity cannot compile or acquire provenance.</summary>
    [Fact]
    public void SelectionIdentityDriftRetainsTheProjectorReason()
    {
        IcCatalogRoutePublication publication = GeneralPublication();
        IcCatalogSelectionDeclaration declaration = publication.Selections[0] with { LayoutId = "undeclared-layout" };
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance,
            [publication with { Selections = [declaration] }]);
        CapabilityRouteIdentity identity = Identity(publication);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused>(source.ReadRuntimeSelections(identity)).Refusal;

        Assert.Equal(IcCatalogIssueCode.SelectionIdentityMismatch, refusal.CatalogIssue?.Code);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
    }

    /// <summary>Cancellation before preload is preserved and does not poison the next uncanceled load.</summary>
    [Fact]
    public void CanceledLoadDoesNotPublishOrPoisonTheSource()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
        CanonicalCapabilityCatalogSource catalog = new(bindings.LoadPolicy, bindings.IsDynamicRoute,
            bindings.ResolveCompiledRoute, bindings.CreateDynamicRouteResolver, bindings.LoadDisclosure,
            bindings.LoadFullImageMetadataPlans, bindings.PreloadDependencies);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        OperationCanceledException error = Assert.Throws<OperationCanceledException>(
            () => catalog.Load(cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        source.PreloadRuntimeDependencies(CancellationToken.None);
        _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available>(source.CreateCatalogBindings());
    }

    /// <summary>Declared logical publication remains separate from the unavailable map-only compiler entry.</summary>
    [Fact]
    public void LogicalPublicationKeepsMapOnlyCompilationUnavailable()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        CapabilityRouteIdentity identity = Identity(GeneralPublication());
        ICanonicalDynamicCompilationAdapter compiler = source.CreateDynamicCompiler().Require();
        CanonicalDynamicRoute publication = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available>(
            source.ReadDynamicRoute(identity)).Value;
        string? declaredFamily = fixture.Catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId)
            .DynamicPublication?.LogicalFamilyId;
        Assert.NotNull(declaredFamily);
        Assert.Equal(declaredFamily, publication.CompilationContract.DeclaredLogicalFamilyId);

        compiler.Compile(identity, null, null, out CompiledComposition? composition,
            out MetadataPlanDefinition? metadata, out IReadOnlyList<CompositionIssue> issues);

        Assert.Null(composition);
        Assert.Null(metadata);
        Assert.Null(IcContractStructuralComparer.FirstDifference(
            new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable,
                "IC compilation refused: " + CapabilityCatalogIssueCodes.RouteUnavailable),
            Assert.Single(issues), "DynamicRefusal"));
    }

    /// <summary>The IC source exposes the real receipt and exact selected dependency closure.</summary>
    [Fact]
    public void IdentityProjectionRetainsEveryAdmittedSourceField()
    {
        IcCatalogRoutePublication publication = GeneralPublication();
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        CapabilityRouteIdentity identity = Identity(publication);
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcCompilationIdentity expected = new(capture.ReceiptSha256, capture.Identity, declaration.SourcePath,
            capture.FileHashes[declaration.SourcePath], declaration.BindingId, selected.Binding.RuleId,
            declaration.PlanId, selected.Naming.Id, capture.UnitHashes[identity.IcId], declaration.LayoutId, identity.IcId);

        IcCompilationIdentity actual = source.ReadRuntimeIdentity(identity, declaration).Require();

        Assert.Equal(expected, actual);
    }

    /// <summary>Diagnostic compilation reuses the IC compiler without claiming a runtime product.</summary>
    [Fact]
    public void DiagnosticPlanUsesTheOneIcCompiler()
    {
        IcCatalogRoutePublication publication = GeneralPublication();
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        CapabilityRouteIdentity identity = Identity(publication);
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = new([new IcResolvedInput("source-1", "source", 1)],
            [new ExplicitMapping("source-contract", 1, ExplicitMappingOperationKind.CopyRange,
                "source-1", new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1),
                OverlapPolicy.Reject, 1, "Synthetic IC compiler comparison")],
            []);
        IcCompiledRulePlan expected = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(fixture.Catalog, selected, request)).Value;

        IcCompiledRulePlan actual = source.CompileRuntimePlan(identity, declaration, request).Require();

        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
        Assert.Null(IcContractStructuralComparer.FirstDifference(
            expected.Plan.OrderedOperations.Select(static operation => new
            {
                operation.OperationId,
                operation.Sequence,
                operation.Reason,
                operation.Provenance,
            }), actual.Plan.OrderedOperations.Select(static operation => new
            {
                operation.OperationId,
                operation.Sequence,
                operation.Reason,
                operation.Provenance,
            }), "OperationIdentity"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(new
        {
            expected.Naming,
            expected.SourceEnvelope,
            expected.Validations,
            expected.CapturedReferences,
            expected.BankValidations,
        }, new
        {
            actual.Naming,
            actual.SourceEnvelope,
            actual.Validations,
            actual.CapturedReferences,
            actual.BankValidations,
        }, "IcCompiledRulePlanEnvelope"));
        _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available>(source.ReadDynamicRoute(identity));
    }

    private ImmutableArray<BuiltInFirmwareSourceRefusal> ObserveRefusals(IcBuiltInFirmwareSource source)
    {
        ImmutableArray<BuiltInFirmwareSourceRefusal>.Builder refusals = ImmutableArray.CreateBuilder<BuiltInFirmwareSourceRefusal>();
        BuiltInFirmwareCatalogBindings v2 = new V2BuiltInFirmwareSource().CreateCatalogBindings().Require();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveV2Dynamic = v2.CreateDynamicRouteResolver();
        foreach (CanonicalCapabilityPolicyRoute row in fixture.Policy.Routes)
        {
            if (v2.IsDynamicRoute(row.Identity))
            {
                _ = resolveV2Dynamic(row.Identity);
                BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                    source.ReadDynamicRoute(row.Identity)).Refusal;
                Assert.Null(IcContractStructuralComparer.FirstDifference(ExpectedRefusal(row.Identity), refusal, "Refusal"));
                refusals.Add(refusal);
            }
            else
            {
                _ = v2.ResolveCompiledRoute(row.Identity);
                _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available>(source.ReadCompiledRoute(row.Identity));
            }
        }
        return refusals.ToImmutable();
    }

    internal static BuiltInFirmwareSourceRefusal ExpectedRefusal(CapabilityRouteIdentity identity)
    {
        if (identity.WorkflowId == ExperienceIds.GeneralMerge)
        {
            const string code = "capability.logical-family-binding.missing";
            return new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, code,
                new IcFileError(IcFileErrorCode.InvalidCompilation, new SourceMark(1, 1), code))
            {
                CompilationIssues = [new CompositionIssue(code, "IC compilation refused: " + code)],
            };
        }
        string fact = identity.WorkflowId switch
        {
            ExperienceIds.CtrlRamReplace => $"Routes[{identity.RouteId}].DynamicPublication.Counterparts",
            ExperienceIds.GeneralReplace => "Dynamic.Publication.Profile.IcNumberInputMode",
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge => "Dynamic.Publication.CompilationContract",
            _ => throw new ArgumentException("No dynamic census declaration for this workflow.", nameof(identity)),
        };
        return new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact, fact);
    }
    private IcCatalogRoutePublication GeneralPublication()
    {
        return fixture.Publications.First(static publication => publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
    }

    private static CapabilityRouteIdentity Identity(IcCatalogRoutePublication publication)
    {
        IcCatalogRouteAxes axes = publication.Axes;
        return new CapabilityRouteIdentity(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
    }
}
