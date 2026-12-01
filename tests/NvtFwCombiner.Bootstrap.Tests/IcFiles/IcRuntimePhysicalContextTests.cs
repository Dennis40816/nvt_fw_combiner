// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates IC physical and naming completeness from runtime publication admission.</summary>
public sealed class IcRuntimePhysicalContextTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>General Merge keeps its exact typed-source refusal while all other naming declarations project.</summary>
    [Fact]
    public void GeneralNamingDeclarationsRetainTheirExactSourceKindRefusal()
    {
        ImmutableArray<IcFileError> failures = NamingFailures();

        IcFileError expected = new(IcFileErrorCode.MissingFact, new(12, 9, "rules/general-merge.yaml"),
            "OutputNamingRequirement.TokenRequirements[ic].SourceKind",
            "legacy Domain token requirements do not match the explicit declaration");
        Assert.Equal(94, fixture.Policy.Routes.Count);
        Assert.Equal(Enumerable.Repeat(expected, 10), failures);
    }

    /// <summary>A diagnostic policy retains every dynamic-entry refusal, including the ten typed compilation failures.</summary>
    [Fact]
    public void NonSupportedDiagnosticPolicyPreservesAllDynamicEntryRefusals()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications, DiagnosticPolicy());
        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = DiagnosticRefusals(source);

        Assert.Equal(94, refusals.Length);
        Assert.Equal(0, fixture.Policy.Routes.Count - refusals.Length);
        Assert.Equal(84, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(10, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.All(fixture.Policy.Routes.Zip(refusals), static pair => Assert.Null(IcContractStructuralComparer.FirstDifference(
            pair.First.Identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge
                ? new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact, "Dynamic.Publication.CompilationContract")
                : IcRuntimeSourceTests.ExpectedRefusal(pair.First.Identity), pair.Second, "DynamicEntryRefusal")));
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
    }

    /// <summary>The physical IC context equals the complete independently projected geometry.</summary>
    [Fact]
    public void StandardPhysicalContextUsesTheIcGeometryAndReceipt()
    {
        IcCatalogRoutePublication publication = fixture.Publications.First(static publication =>
            publication.Axes.WorkflowId == ExperienceIds.StandardMerge);
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        CapabilityRouteIdentity identity = RouteIdentity(publication);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        IcRuleSelection selection = Select(identity, declaration);
        IcPhysicalMapCompilationContext expected = Assert.IsType<IcFileResult<IcPhysicalMapCompilationContext>.Success>(
            IcContractProjector.ProjectPhysicalContext(selection, source.ReadRuntimeIdentity(identity, declaration).Require(),
                identity.MapVariant)).Value;

        IcPhysicalMapCompilationContext actual = source.ReadRuntimePhysicalContext(identity, declaration).Require();

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Geometry, actual.Geometry, "Geometry"));
        Assert.Equal(expected.IcIdentity, actual.IcIdentity);
        Assert.Equal(expected.MapId, actual.MapId);
        Assert.Equal(expected.Banks, actual.Banks);
        Assert.Equal(expected.ContractFacts, actual.ContractFacts);
        Assert.Null(actual.TopologySelection);
        Assert.Null(actual.SourceEnvelope);
        _ = Assert.Throws<InvalidOperationException>(() => actual.FamilyContentHash);
    }

    /// <summary>A receipt that names another layout cannot acquire physical map context.</summary>
    [Fact]
    public void PhysicalContextRejectsSelectionIdentityDrift()
    {
        IcCatalogRoutePublication publication = fixture.Publications.First(static publication =>
            publication.Axes.WorkflowId == ExperienceIds.StandardMerge);
        IcCatalogSelectionDeclaration declaration = publication.Selections[0];
        CapabilityRouteIdentity identity = RouteIdentity(publication);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        IcCompilationIdentity original = source.ReadRuntimeIdentity(identity, declaration).Require();
        IcCompilationIdentity changed = new(original.ReceiptSha256, original.Tree, original.SourcePath, original.SourceH1,
            original.BindingId, original.RuleId, original.PlanId, original.NamingId, original.UnitH3, "other-layout", original.MemberId);

        IcFileError error = Assert.IsType<IcFileResult<IcPhysicalMapCompilationContext>.Failure>(
            IcContractProjector.ProjectPhysicalContext(Select(identity, declaration), changed, identity.MapVariant)).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("Context.IcIdentity", error.Subject);
    }

    /// <summary>Retained postbuild profiles are the complete original owner values.</summary>
    [Fact]
    public void PostbuildProfilesReuseTheCompleteCatalogValues()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        Assert.All(BuiltInPostbuildProfileCatalog.All, profile =>
            Assert.Same(profile, source.ReadPostbuildProfile(profile.ProcessorId).Require()));
    }

    /// <summary>Retained TP maps come from the original independent catalog.</summary>
    [Theory]
    [InlineData("NT51925", "2.0.0")]
    [InlineData("NT51926", "1.4.1")]
    [InlineData("NT51926", "2.0.0")]
    [InlineData("NT51950", "2.0.0")]
    [InlineData("NT51951", "2.0.0")]
    public void TpMapRetainsTheWholeOriginalOwnerValue(string icId, string commonFirmwareVersion)
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        BuiltInFirmwareSourceResult<TpFlashMapProfile> expected = new V2BuiltInFirmwareSource().ReadTpFlashMap(icId, commonFirmwareVersion);
        BuiltInFirmwareSourceResult<TpFlashMapProfile> actual = source.ReadTpFlashMap(icId, commonFirmwareVersion);

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "TpMap"));
    }

    /// <summary>A missing retained postbuild declaration remains a typed refusal.</summary>
    [Fact]
    public void MissingPostbuildProfileCannotBecomeAnEmptyProfile()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile>.Refused>(
            source.ReadPostbuildProfile("undeclared-processor")).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Postbuild[undeclared-processor].UniqueDeclaration", refusal.Fact);
    }

    /// <summary>A per-route source refusal cannot publish a partial production catalog.</summary>
    [Fact]
    public void ProductionCatalogStillLoadsAllOrNothing()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, fixture.Publications);
        BuiltInFirmwareCatalogBindings bindings = source.CreateCatalogBindings().Require();
        CanonicalCapabilityCatalogSource catalog = new(bindings.LoadPolicy, bindings.IsDynamicRoute,
            bindings.ResolveCompiledRoute, bindings.CreateDynamicRouteResolver, bindings.LoadDisclosure,
            bindings.LoadFullImageMetadataPlans, bindings.PreloadDependencies);

        CapabilityCatalogLoadResult result = catalog.Load(CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.Candidate);
        Assert.NotEmpty(result.Issues);
        _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available>(source.CreateCatalogBindings());
    }
    private ImmutableArray<IcFileError> NamingFailures()
    {
        List<IcFileError> failures = [];
        foreach (IcCatalogRoutePublication publication in fixture.Publications)
        {
            foreach (IcCatalogSelectionDeclaration declaration in publication.Selections)
            {
                if (IcContractProjector.ProjectNaming(Select(RouteIdentity(publication), declaration)) is
                    IcFileResult<CompiledOutputNamingRequirement>.Failure failure)
                {
                    failures.Add(failure.Error);
                }
            }
        }
        return [.. failures];
    }

    private ImmutableArray<BuiltInFirmwareSourceRefusal> DiagnosticRefusals(IcBuiltInFirmwareSource source)
    {
        return [.. fixture.Policy.Routes.Select(row => Assert.IsType<
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(source.ReadDynamicRoute(row.Identity)).Refusal)];
    }

    private CanonicalCapabilityPolicySnapshot DiagnosticPolicy()
    {
        return fixture.Policy with
        {
            Routes = [.. fixture.Policy.Routes.Select(static row => row with
            {
                Publication = new PinnedCapabilityDecision<CapabilityPublicationStatus>(row.Publication.DecisionId,
                    row.Identity.RouteId, row.CapabilityFingerprint, CapabilityPublicationStatus.TestOnly,
                    row.Publication.SourceReference),
            })],
        };
    }

    private IcRuleSelection Select(CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration)
    {
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
    }

    private static CapabilityRouteIdentity RouteIdentity(IcCatalogRoutePublication publication)
    {
        IcCatalogRouteAxes axes = publication.Axes;
        return new CapabilityRouteIdentity(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
    }
}
