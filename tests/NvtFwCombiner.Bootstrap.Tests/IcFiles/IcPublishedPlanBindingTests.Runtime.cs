// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks request-owned runtime binding independently of exact example fingerprints.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>Runtime mapping lengths and target ranges need not match the published example.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    public void RuntimeMappingsBindTheirFullPlanWhileExactAdmissionRefuses(long length, long target)
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcRuleCompileRequest request = RuntimeRequest(length, target);

        (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = AssertRuntimeSuccess(IcPublishedPlanBinding.Admit(
            route, declaration, catalog, source, new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId), request,
            RuntimeOutputFacts(declaration))).Value;

        Assert.Same(route, binding.Route);
        Assert.Same(declaration, binding.Selection);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
            Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(route, declaration, plan.Plan).Refusal).Kind);
        IcCatalogSelectedFacts facts = Assert.IsType<IcCatalogProjection>(
            IcCatalogProjector.Project(catalog, [route.Publication]).Projection).Routes[0].Selections[0];
        Assert.True(binding.Matches(route.RouteId, facts));
    }

    /// <summary>Missing authority, a wrong kind, a different tree and foreign declarations retain distinct refusal codes.</summary>
    [Theory]
    [InlineData(0, (int)IcFileErrorCode.RuntimeSpecializationNotDeclared, "profile.ic.runtime-specialization.not-declared")]
    [InlineData(1, (int)IcFileErrorCode.UnsupportedPlan, ExperienceIds.GeneralMerge)]
    [InlineData(2, (int)IcFileErrorCode.InvalidCompilation, "capability.compilation.source-mismatch")]
    [InlineData(3, (int)IcFileErrorCode.DanglingReference, "profile.v2.selection.stale")]
    [InlineData(4, (int)IcFileErrorCode.NoVariant, nameof(IcPublishedPlanRefusalKind.SelectionNotDeclared))]
    [InlineData(5, (int)IcFileErrorCode.UnsupportedPlan, ExperienceIds.GeneralMerge)]
    public void RuntimeAuthorityAndSelectionFailuresKeepTheirOwnCodes(int mutation, int expectedCode, string expectedSubject)
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcRuntimePlanAuthority? authority = mutation switch
        {
            0 => null,
            1 => new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, source.TreeDigest, route.RouteId),
            2 => new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, new string('b', 64), route.RouteId),
            5 => new IcRuntimePlanAuthority((IcRuntimePlanKind)99, source.TreeDigest, route.RouteId),
            _ => new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId),
        };
        IcRuleCatalog candidate = mutation == 3 ? IcRuleRouteComparisonFixture.LoadCatalog() : catalog;
        IcCatalogSelectionDeclaration selected = mutation == 4 ? declaration with { BindingId = "undeclared" } : declaration;

        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, selected, candidate, source, authority, RuntimeRequest(1, 0))).Error;

        Assert.Equal((IcFileErrorCode)expectedCode, error.Code);
        Assert.Equal(expectedSubject, error.Subject);
    }

    /// <summary>A source range outside its concrete binding preserves the existing compiler's complete error.</summary>
    [Fact]
    public void RuntimeInvalidRequestRetainsTheCompilerError()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcRuleCompileRequest request = RuntimeRequest(2, 0) with { Inputs = [new IcResolvedInput("source-1", "source", 1)] };
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcFileError expected = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, selection, request)).Error;

        IcFileError actual = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId), request,
                RuntimeOutputFacts(declaration))).Error;

        Assert.Equal("profile.v2.logical.source-out-of-bounds", actual.Subject);
        Assert.Equal(expected, actual);
    }

    /// <summary>A published General Replace route derives reference authority and accepts a legal runtime range.</summary>
    [Fact]
    public void RuntimeReferenceRouteBindsItsCompiledRequest()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(static row => row.Publication.Axes.WorkflowId == ExperienceIds.GeneralReplace);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcMappingPolicy policy = selected.Plan.UserMappings[0];
        long target = selected.Layout.Regions[policy.AllowedRegions[0]].Range.Start;
        IcRuleCompileRequest request = new([new IcResolvedInput("reference-base", "reference-base", selected.Layout.Size.Length!.Value),
            new IcResolvedInput("source-1", policy.Input, 3)], [new ExplicitMapping("runtime-reference", 1,
                ExplicitMappingOperationKind.ReplaceRange, "source-1", new ByteRange(1, 2), CompositionAddressSpaceIds.OutputImage,
                new ByteRange(target, 2), OverlapPolicy.Reject, 1, "Synthetic reference mapping")], []);
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);

        (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(IcPublishedPlanBinding.Admit(
                route, declaration, catalog, source, new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, source.TreeDigest, route.RouteId), request)).Value;

        Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
            Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(route, declaration, plan.Plan).Refusal).Kind);
    }

    /// <summary>A composite publication derives bank authority and preserves the bank compiler's refusal.</summary>
    [Fact]
    public void RuntimeBankRouteRetainsTheBankCompilerError()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(static row => row.DynamicPublication?.CompositeProfileId is not null);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcResolvedInput reference = new("reference-base", "reference-base", 1);
        IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest([reference], [], []),
            new FirmwareArtifactPayload("reference-base", new byte[1]), reference,
            new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "ic-count"), []);
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcFileError expected = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, selected, request)).Error;

        IcFileError actual = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Bank, source.TreeDigest, route.RouteId), request)).Error;

        Assert.NotEqual(IcFileErrorCode.UnsupportedPlan, actual.Code);
        Assert.Equal(expected, actual);
    }

    private static (IcRuleCatalog Catalog, IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) RuntimeCase()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(static candidate =>
            candidate.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        return (catalog, route, route.Publication.Selections[0]);
    }

    private static IcRuleCompileRequest RuntimeRequest(long length, long target)
    {
        return new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", length)],
            [new ExplicitMapping("runtime-mapping", 1, ExplicitMappingOperationKind.CopyRange, "source-1",
                new ByteRange(0, length), CompositionAddressSpaceIds.OutputImage, new ByteRange(target, length),
                OverlapPolicy.Reject, 1, "Synthetic runtime mapping")], []);
    }

    private static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success AssertRuntimeSuccess(
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result)
    {
        if (result is IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure failure)
        {
            TestContext.Current.TestOutputHelper!.WriteLine(IcStaticRoutePublicationTests.RefusalDescription<IcCompiledRulePlan>(
                IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcCompiledRulePlan>(failure.Error)));
            Assert.Fail(IcStaticRoutePublicationTests.RefusalDescription<IcCompiledRulePlan>(
                IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcCompiledRulePlan>(failure.Error)));
        }
        return Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(result);
    }
}
