namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Feature-scoped CanonicalCatalogBoundaryTests repository checks.</summary>
public sealed partial class CanonicalCatalogBoundaryTests
{

    /// <summary>Metadata read envelopes are derived by the canonical family, not revalidated by the compiler.</summary>
    [Fact]
    public void V2InputGeometryUsesCanonicalMetadataReadEnvelope()
    {
        string profiles = ReadProfileSources();
        string domain = ReadDomainSources();

        AssertDoesNotContainAny(profiles, "TryResolveMetadataReadEnd");
        AssertContainsAll(domain, "GetMaximumMetadataReadEnd");
    }

    /// <summary>Canonical graph validation owns cycle traversal for Domain facts and Profiles alias normalization.</summary>
    [Fact]
    public void CanonicalDependencyTraversalHasOneOwner()
    {
        string profiles = ReadProfileSources();
        string domain = ReadDomainSources();

        AssertContainsAll(domain, "AcyclicDependencyGraph.Sort");
        AssertContainsAll(profiles, "AcyclicDependencyGraph.Sort");
        AssertDoesNotContainAny(profiles, "DependencyVisitState", "DependencyFrame", "CapabilityDirect");
        AssertDoesNotContainAny(domain, "ParentVisitState");
    }
}
