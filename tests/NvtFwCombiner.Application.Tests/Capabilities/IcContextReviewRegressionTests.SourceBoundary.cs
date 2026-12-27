// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>A retained reader cannot compare or bind identities across IC source trees.</summary>
public sealed partial class IcContextReviewRegressionTests
{
    /// <summary>Both directions refuse before comparing a foreign artifact's existing fingerprint.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForeignSourceRefusesBeforeBoundFingerprintComparison(bool publishedFromFirstTree)
    {
        CompiledComposition first = IcCompilationContractTestFixture.Runtime();
        CompiledComposition second = IcCompilationContractTestFixture.OtherTreeRuntime();
        CompiledComposition published = publishedFromFirstTree ? first : second;
        CompiledComposition foreign = (publishedFromFirstTree ? second : first).BindCapabilityFingerprint(new string('0', 64));
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(published);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() => route.BindCompilation(foreign));

        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
    }

    /// <summary>Static materialization checks its explicit source contract before fingerprint binding.</summary>
    [Fact]
    public void StaticDefinitionRefusesForeignSourceBeforeFingerprintBinding()
    {
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(IcCompilationContractTestFixture.Static().Composition);
        CompiledComposition foreign = IcCompilationContractTestFixture.OtherTreeRuntime()
            .BindCapabilityFingerprint(new string('0', 64));

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() => new CanonicalCapabilityDefinition(
            route.Identity, route.CapabilityFingerprint, foreign, route.Authoring, route.Publication, route.Evidence,
            compilationContract: route.CompilationContract));

        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
    }

    /// <summary>Resolved materialization checks its explicit source contract before fingerprint binding.</summary>
    [Fact]
    public void ResolvedCapabilityRefusesForeignSourceBeforeFingerprintBinding()
    {
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(IcCompilationContractTestFixture.Runtime());
        CompiledComposition foreign = IcCompilationContractTestFixture.OtherTreeRuntime()
            .BindCapabilityFingerprint(new string('0', 64));

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() => new ResolvedCapability(
            route.Identity, route.CapabilityFingerprint, foreign, route.Authoring, route.Publication, route.Evidence,
            MetadataPlanDefinition.Empty.Resolve(route.ResolutionToken), route.ResolutionToken, route.CompilationContract));

        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
    }
}
