namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class CanonicalCatalogBoundaryTests
{
    /// <summary>Compiled validations reuse the canonical Domain definitions.</summary>
    [Fact]
    public void NormalizedValidationsUseDomainCanonicalDefinitions()
    {
        string profiles = ReadProfileSources();
        string domain = ReadDomainSources();

        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "V2",
            "CompositionProfileValidation.cs")));
        Assert.DoesNotContain("abstract record CompositionProfileValidation", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("MetadataValueProfileValidation", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("ViewByteAssertionProfileValidation", profiles, StringComparison.Ordinal);
        Assert.Contains("ValidationRequirementDefinition", domain, StringComparison.Ordinal);
    }
}
