using NvtFwCombiner.Application.Capabilities;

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
}
