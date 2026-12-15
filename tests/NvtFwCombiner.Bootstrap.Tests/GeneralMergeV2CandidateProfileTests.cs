using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Direct bundle evidence for routed logical-output Customized Merge profiles.</summary>
public sealed class GeneralMergeV2CandidateProfileTests
{
    /// <summary>Verifies each candidate binds one exact member of its snapshot family without a physical map claim.</summary>
    [Theory]
    [InlineData(
        "nt51917-nt51927-customized-merge-logical-candidate",
        "1aa750dd8546a3eb87b003bceaa92742eebfd2e7b79d766b0f2d29a729b24c32",
        "nt51927-standard-merge",
        "nt51927-nt51928.json",
        "nt51917-nt51927-nt51928-canonical-container",
        "NT51917",
        "nt51917-customized-merge-logical-candidate")]
    [InlineData(
        "nt51917-nt51927-customized-merge-logical-candidate",
        "1aa750dd8546a3eb87b003bceaa92742eebfd2e7b79d766b0f2d29a729b24c32",
        "nt51927-standard-merge",
        "nt51927-nt51928.json",
        "nt51917-nt51927-nt51928-canonical-container",
        "NT51927",
        "nt51927-customized-merge-logical-candidate")]
    [InlineData(
        "nt51923-nt51926-customized-merge-logical-candidate",
        "64c75950e0f38978363f099cf20ce6d5463c36785f57a4c7928e579b798d21bc",
        "nt51923-standard-merge",
        "nt51923-nt51926.json",
        "nt51923-nt51926",
        "NT51923",
        "nt51923-customized-merge-logical-candidate")]
    [InlineData(
        "nt51923-nt51926-customized-merge-logical-candidate",
        "64c75950e0f38978363f099cf20ce6d5463c36785f57a4c7928e579b798d21bc",
        "nt51923-standard-merge",
        "nt51923-nt51926.json",
        "nt51923-nt51926",
        "NT51926",
        "nt51926-customized-merge-logical-candidate")]
    [InlineData(
        "nt51928-customized-merge-logical-candidate",
        "910af005b23e7855d82e80abd355080fd58d91bcb03242903bd2880e5a9356c7",
        "nt51927-standard-merge",
        "nt51927-nt51928.json",
        "nt51917-nt51927-nt51928-canonical-container",
        "NT51928",
        "nt51928-customized-merge-logical-candidate")]
    [InlineData(
        "nt51950-nt51951-customized-merge-logical-candidate",
        "3b9e2081c8378fe26488686bedbade3a6120d70b7c796f9c2a6da786ddeb127a",
        "nt51950-nt51951-standard-merge",
        "nt51950-nt51951-dp-perspective.json",
        "nt51950-nt51951-dp-perspective",
        "NT51950",
        "nt51950-customized-merge-logical-candidate")]
    [InlineData(
        "nt51950-nt51951-customized-merge-logical-candidate",
        "3b9e2081c8378fe26488686bedbade3a6120d70b7c796f9c2a6da786ddeb127a",
        "nt51950-nt51951-standard-merge",
        "nt51950-nt51951-dp-perspective.json",
        "nt51950-nt51951-dp-perspective",
        "NT51951",
        "nt51951-customized-merge-logical-candidate")]
    [InlineData(
        "nt51919-nt51929-nt51932-customized-merge-logical-candidate",
        "1dee27c6d7ad25269662b55eac5a1fa88b01b8adc1bcbadaeeae0dbd7de35ac2",
        "nt51929-standard-merge",
        "nt51929-nt51932.json",
        "nt51929-nt51932",
        "NT51919",
        "nt51919-customized-merge-logical-candidate")]
    [InlineData(
        "nt51919-nt51929-nt51932-customized-merge-logical-candidate",
        "1dee27c6d7ad25269662b55eac5a1fa88b01b8adc1bcbadaeeae0dbd7de35ac2",
        "nt51929-standard-merge",
        "nt51929-nt51932.json",
        "nt51929-nt51932",
        "NT51929",
        "nt51929-customized-merge-logical-candidate")]
    [InlineData(
        "nt51919-nt51929-nt51932-customized-merge-logical-candidate",
        "1dee27c6d7ad25269662b55eac5a1fa88b01b8adc1bcbadaeeae0dbd7de35ac2",
        "nt51929-standard-merge",
        "nt51929-nt51932.json",
        "nt51929-nt51932",
        "NT51932",
        "nt51932-customized-merge-logical-candidate")]
    public void CandidateBundleCompilesOnlyItsExactLogicalFamilyMember(
        string bundleDirectory,
        string bundleContentHash,
        string sourceBundleDirectory,
        string familyFileName,
        string familyId,
        string memberId,
        string profileId)
    {
        ArgumentNullException.ThrowIfNull(bundleDirectory);
        ArgumentNullException.ThrowIfNull(bundleContentHash);
        ArgumentNullException.ThrowIfNull(sourceBundleDirectory);
        ArgumentNullException.ThrowIfNull(familyFileName);
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(memberId);
        ArgumentNullException.ThrowIfNull(profileId);

        using var workspace = TempWorkspace.Create();
        TrustedProfileBundleCatalog catalog = BuiltInProfileMaterializationTestSupport.LoadSourceCandidateCatalog(
            workspace,
            bundleDirectory,
            bundleContentHash);
        V2CompositionPlanCompileResult compile = catalog.CompileLogicalOutput(
            profileId,
            "0.1.0",
            memberId,
            new V2LogicalOutputCompileRequest(
                new GeneralMergeOutputInitializer(16),
                [new V2ExplicitMappingInputBinding("source-a", "source", 4)],
                [new ExplicitMapping(
                    "copy-source",
                    1,
                    ExplicitMappingOperationKind.CopyRange,
                    "source-a",
                    new ByteRange(1, 3),
                    CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(0, 3),
                    OverlapPolicy.Reject,
                    1,
                    "candidate contract test")]));

        CompiledComposition composition = Assert.IsType<CompiledComposition>(compile.CompiledComposition);
        Assert.True(compile.IsCompiled);
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, composition.Eligibility);
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(composition.V2Details);
        LogicalOutputV2CompilationContext context = Assert.IsType<LogicalOutputV2CompilationContext>(
            details.Provenance.Context);
        Assert.Equal(familyId, context.FamilyId);
        Assert.Equal(memberId, context.MemberId);
        Assert.Equal(CompiledProfilePromotionStage.ExecutableCandidate, details.Provenance.Promotion.Stage);
        Assert.Equal(CompiledOutputNameRendererKind.Static, details.OutputNamingRequirement.RendererKind);
        Assert.Null(details.OutputNamingRequirement.RuleId);
        Assert.Equal(CompiledOutputArtifactType.Unspecified, details.OutputNamingRequirement.OutputArtifactType);
        Assert.Empty(details.OutputNamingRequirement.TokenRequirements);
        Assert.Empty(details.RegionAccessContract.Requirements);
        Assert.Empty(details.RegionAccessContract.ResolvedViews);
        byte[] sourceFamily = File.ReadAllBytes(
            RepositoryPaths.FromRepositoryRoot(
                "profiles",
                "built-in",
                sourceBundleDirectory,
                "families",
                familyFileName));
        byte[] candidateFamily = File.ReadAllBytes(
            Path.Combine(workspace.Root, "families", familyFileName));
        if (StringComparer.Ordinal.Equals(
                bundleDirectory,
                "nt51919-nt51929-nt51932-customized-merge-logical-candidate"))
        {
            Assert.False(sourceFamily.SequenceEqual(candidateFamily));
        }
        else
        {
            Assert.Equal(sourceFamily, candidateFamily);
        }
    }
}
