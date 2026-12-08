// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>The shared plan retains every product value from the original two-compile path.</summary>
    [Theory]
    [InlineData("NT51917", "nt51927-standard-merge-256k")]
    [InlineData("NT51919", "nt51919-standard-merge-256k")]
    [InlineData("NT51923", "nt51923-standard-merge-256k")]
    [InlineData("NT51926", "nt51926-standard-merge-256k")]
    [InlineData("NT51927", "nt51927-standard-merge-256k")]
    [InlineData("NT51929", "nt51929-standard-merge-256k")]
    [InlineData("NT51932", "nt51932-standard-merge-256k")]
    public void StaticProductEqualsOriginalTwoCompilePath(string icId, string mapId)
    {
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.StandardMerge, "selector-free", mapId);
        IcBuiltInFirmwareSource source = new(Infrastructure.IcFiles.BuiltInIcTreeSource.Instance);
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(candidate => candidate.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
        // Preserve the original order: admission, policy join, independent compile, materialization.
        IcPublishedPlanBinding binding = source.CompilePublishedPlanBinding(identity, declaration, request).Require();
        IcCatalogRouteFacts joined = source.ReadRuntimeSelections(identity, [binding]).Require();
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selection, request)).Value;
        Assert.True(binding.Matches(identity.RouteId, joined.Selections[0]));
        Assert.Equal(binding.PlanFingerprint, CompiledComposition.FingerprintRulePlan(compiled.Plan));
        CanonicalCompiledRoute expected = source.Publication.MaterializeStaticProduct(
            identity, Assert.Single(row.Profiles), selection, compiled, request, binding).Require();

        CanonicalCompiledRoute actual = source.ReadCompiledRoute(identity).Require();

        Assert.Empty(IcContractStructuralComparer.AllDifferences(ProductValues(expected), ProductValues(actual), "StaticProduct"));
        Assert.Equal(expected.CapabilityFingerprint, actual.CapabilityFingerprint);
        Assert.Equal(expected.Composition.CompilationFingerprint, actual.Composition.CompilationFingerprint);
        Assert.Equal(binding.PlanFingerprint, CompiledComposition.FingerprintRulePlan(actual.Composition.Plan));
        output.WriteLine($"{identity.RouteId}: plan={binding.PlanFingerprint}; capability={actual.CapabilityFingerprint}; " +
            $"compilation={actual.Composition.CompilationFingerprint}");
    }
}
