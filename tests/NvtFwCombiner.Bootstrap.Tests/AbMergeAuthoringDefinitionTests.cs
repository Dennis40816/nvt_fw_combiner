using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Real trusted declarations can be inspected before compiling any output.</summary>
public sealed class AbMergeAuthoringDefinitionTests
{

    /// <summary>Declaration membership matches real normal compilation without projecting output geometry.</summary>
    [Theory]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", true)]
    [InlineData("NT51950", "2-plus-ic", "nt51950-ab-cascade-maps", true)]
    [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k", true)]
    [InlineData("NT51929", "selector-free", "nt51929-ab-merge-512k", false)]
    public void TrustedDeclarationMatchesCompiledInputMembership(string ic, string count, string maps, bool hasPolicy)
    {
        var catalog = new CanonicalCapabilityCatalog(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        Assert.True(catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        ResolvedCapabilityRoute route = Assert.Single(catalog.GetCurrentSnapshot().DynamicRoutes,
            candidate => candidate.Identity.IcId == ic && candidate.Identity.WorkflowId == ExperienceIds.AbMerge &&
                candidate.Identity.IcCountVariant == count && candidate.Identity.MapVariant == maps);
        var compiler = new CanonicalCapabilityCompilerAdapter(catalog, CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require());
        Assert.True(compiler.TryGetAbAuthoringDefinition(route, out CanonicalAbAuthoringDefinition? declaration,
            out IReadOnlyList<CompositionIssue> issues));
        Assert.Empty(issues);
        Assert.NotNull(declaration);
        Assert.Equal(route.CompilationContract.ProfileId, declaration.ProfileId);
        Assert.Equal(route.CompilationContract.ProfileVersion, declaration.ProfileVersion);
        Assert.Equal(route.CompilationContract.TrustedDefinitionSha256, declaration.BundleContentHash);
        Assert.All(declaration.InputBindings, binding =>
        {
            Assert.Null(binding.RequiredEndExclusive);
            Assert.Null(binding.ExpectedOuterLengths);
        });
        AuthoringCapabilityCatalogSnapshot discovery = AuthoringCapabilityCatalogSnapshot.FromDynamicRoute(route,
            declaration.InputBindings.Select(binding => binding.SlotId));
        Assert.Null(Assert.Single(discovery.Routes).ExactCapability);
        Assert.False(discovery.Routes[0].ExecutionAdmitted);
        Assert.Equal(hasPolicy, declaration.TpAInputBinding is not null);
        Assert.Equal(hasPolicy, declaration.TpBInputBinding is not null);

        Assert.True(compiler.TryCompilePublishedDynamicCapability(route.Identity, null, declaration.SelectionGroupMemberSlotIds,
            out CompiledComposition? normal, out _, out issues, route.AbMergeTopologyChoice?.Selection));
        Assert.Empty(issues);
        Assert.NotNull(normal);
        Assert.Equal(normal.V2Details.InputContract.SpaceBindings.Select(binding => (binding.SlotId, binding.AddressSpaceId)).Order(),
            declaration.InputBindings.Select(binding => (binding.SlotId, binding.AddressSpaceId)).Order());
        Assert.Equal(route.CompilationContract.OfferedSelectionGroupMemberSlotIds, declaration.SelectionGroupMemberSlotIds);
        Assert.Equal(route.CompilationContract.SemanticBindingIds,
            declaration.SelectionGroupMemberSlotIds.Concat(declaration.UnofferedAuxiliaryGroupMemberSlotIds).Order(StringComparer.Ordinal));
    }

}
