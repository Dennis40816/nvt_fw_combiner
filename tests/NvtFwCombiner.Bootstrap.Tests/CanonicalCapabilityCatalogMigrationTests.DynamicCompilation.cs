using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCapabilityCatalogMigrationTests
{

    /// <summary>Dynamic compilation contracts reject malformed definition bounds at construction.</summary>
    [Fact]
    public void DynamicCompilationContractRejectsMalformedDefinitionBounds()
    {
        const string profileId = "profile";
        const string profileVersion = "1.0.0";
        const string semanticId = "compiler-semantic";
        string hash = new('a', 64);

        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                "not-a-sha256",
                ["map"],
                semanticId));
        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                hash,
                [""],
                semanticId));
        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                hash,
                [],
                semanticId));
        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                hash,
                ["map"],
                semanticId,
                [" "]));
        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                hash,
                ["map"],
                CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId));
        _ = Assert.Throws<ArgumentException>(() =>
            new CanonicalCapabilityCompilationContract(
                profileId,
                profileVersion,
                hash,
                ["map"],
                CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
                allowsLogicalOutput: true));
    }

    private static ResolvedCapabilityRoute PublishWithContract(
        ResolvedCapabilityRoute source,
        CanonicalCapabilityCompilationContract contract)
    {
        string fingerprint = CapabilityDefinitionFingerprint.Compute(
            source.Identity,
            contract.ProfileId,
            contract.ProfileVersion,
            contract.TrustedDefinitionSha256,
            contract.AllowedMapVariantIds,
            contract.CompilerSemanticId,
            contract.SemanticBindingIds);
        var definition = new CanonicalDynamicCapabilityDefinition(
            source.Identity,
            fingerprint,
            contract,
            Repin(source.Authoring, fingerprint),
            Repin(source.Publication, fingerprint),
            Repin(source.Evidence, fingerprint));
        var catalog = new CanonicalCapabilityCatalog(
            new SingleCandidateSource(new CanonicalCapabilityCatalogCandidate(
                "semantic-drift-test",
                "1.0.0",
                new string('a', 64),
                [],
                [definition])));
        CapabilityCatalogReloadResult reload = catalog.Reload(
            TestContext.Current.CancellationToken);

        Assert.True(reload.Succeeded);
        return Assert.Single(reload.Snapshot!.DynamicRoutes);
    }

    private static PinnedCapabilityDecision<TValue> Repin<TValue>(
        PinnedCapabilityDecision<TValue> decision,
        string fingerprint)
        where TValue : struct, Enum
    {
        return new(
            decision.DecisionId,
            decision.RouteId,
            fingerprint,
            decision.Value,
            decision.SourceReference);
    }

    private static CompiledComposition WithoutSelectionGroups(
        CompiledComposition composition)
    {
        V2CompiledCompositionDetails source = composition.V2Details;
        var inputContract = new CompiledInputContract(
            source.InputContract.Slots,
            source.InputContract.SpaceBindings,
            selectionGroups: []);
        var details = new V2CompiledCompositionDetails(
            composition.V2Details.ProfileId,
            composition.V2Details.ProfileVersion,
            composition.V2Details.ExperienceId,
            composition.V2Details.CompositionKind,
            source.Provenance,
            inputContract,
            source.RegionAccessContract,
            source.OutputNamingRequirement,
            source.IcNumberInputMode);
        return CompiledComposition.CreateV2RuntimeExecutable(composition.Plan, details);
    }

    private static CompiledComposition WithLogicalFamilyId(
        CompiledComposition composition,
        string familyId)
    {
        V2CompiledCompositionDetails source = composition.V2Details;
        V2CompilationProvenance provenance = source.Provenance;
        LogicalOutputV2CompilationContext context =
            Assert.IsType<LogicalOutputV2CompilationContext>(provenance.Context);
        var changedProvenance = new V2CompilationProvenance(
            provenance.Bundle,
            provenance.ProfileEntry,
            new LogicalOutputV2CompilationContext(
                familyId,
                context.FamilyVersion,
                context.FamilyContentHash,
                context.MemberId),
            provenance.Promotion,
            provenance.ProfileEvidenceRefs,
            provenance.ValidationRequirements,
            provenance.RequiredCapabilities);
        var details = new V2CompiledCompositionDetails(
            composition.V2Details.ProfileId,
            composition.V2Details.ProfileVersion,
            composition.V2Details.ExperienceId,
            composition.V2Details.CompositionKind,
            changedProvenance,
            source.InputContract,
            source.RegionAccessContract,
            source.OutputNamingRequirement,
            source.IcNumberInputMode);
        return CompiledComposition.CreateV2(composition.Plan, details);
    }
}
