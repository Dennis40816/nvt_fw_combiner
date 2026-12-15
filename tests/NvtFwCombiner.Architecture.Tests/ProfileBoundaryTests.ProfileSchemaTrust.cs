namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ProfileBoundaryTests
{
    /// <summary>Firmware-family Profiles lowering consumes only the trusted schema-owned shape.</summary>
    [Fact]
    public void FirmwareFamilyShapeValidationStaysAtTheTrustedSchemaGateway()
    {
        string normalizerRoot = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "FirmwareFamilies");
        string normalizer = string.Join(
            Environment.NewLine,
            Directory.EnumerateFiles(normalizerRoot, "FirmwareFamilyResolutionNormalizer*.cs")
                .OrderBy(static path => path, StringComparer.Ordinal)
                .Select(File.ReadAllText));

        AssertDoesNotContainAny(normalizer, "RequireList(", "Require(", "ValidateDistinctFactIds(",
            ".ValueKind", "document.SchemaVersion", "Required array is missing.",
            "must be declared together.");
        Assert.DoesNotContain(
            "require firmware-family schema version",
            normalizer,
            StringComparison.OrdinalIgnoreCase);
        AssertDoesNotContainAny(normalizer, "Expected firmware-family schema version",
            "perfectFamilyMembers", "SharedBindingKey", "member-specific map",
            "more than one shared relationship", "NormalizeCoveragePolicy", "RequireFactId",
            "public static partial class FirmwareFamilyResolutionNormalizer");
        Assert.Equal(1, CountOccurrences(
            normalizer,
            "ArgumentNullException.ThrowIfNull(document);"));

        string definition = ReadText(
            "src/NvtFwCombiner.Domain/Firmware/FirmwareFamilyResolutionDefinition.cs");
        AssertContainsAll(definition, "ValidateFamilyRelationships(", "HasMemberAlias(");
    }

}
