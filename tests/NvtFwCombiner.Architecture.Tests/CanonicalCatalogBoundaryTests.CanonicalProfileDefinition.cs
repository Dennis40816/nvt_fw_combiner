namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class CanonicalCatalogBoundaryTests
{
    /// <summary>Raw profile-admission vocabulary remains an internal normalization and compilation seam.</summary>
    [Fact]
    public void RawProfileAdmissionVocabularyRemainsInternal()
    {
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Domain",
            "Composition",
            "CompiledCapabilityAdmission.cs")));
        Assert.DoesNotContain("CompiledCapabilityAdmission", ReadDomainSources(), StringComparison.Ordinal);
        string capabilitySources = ReadText(
            "src/NvtFwCombiner.Domain/Firmware/FirmwareCapabilityFact.cs");
        Assert.DoesNotContain("public enum FirmwareCapabilityState", capabilitySources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class FirmwareCapabilityFact", capabilitySources, StringComparison.Ordinal);

        string familyRelationshipSources = ReadText(
            "src/NvtFwCombiner.Domain/Firmware/FirmwareFamilyRelationship.cs");
        Assert.DoesNotContain("public enum FirmwareSharedFactRole", familyRelationshipSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public enum FirmwareSharedFactKind", familyRelationshipSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class FirmwareSharedFactReference", familyRelationshipSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public abstract class FirmwareFamilyRelationship", familyRelationshipSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class PerfectFamilyRelationship", familyRelationshipSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class SharedFactRelationship", familyRelationshipSources, StringComparison.Ordinal);

        string regionTemplateSources = ReadText(
            "src/NvtFwCombiner.Domain/Firmware/FirmwareRegionTemplate.cs");
        Assert.DoesNotContain("public sealed record FirmwareRelativeRegion", regionTemplateSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class FirmwareRegionTemplate", regionTemplateSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public sealed class FirmwareRegionInstance", regionTemplateSources, StringComparison.Ordinal);

        string compiledRegionAccessSources = ReadText(
            "src/NvtFwCombiner.Domain/Composition/CompiledRegionAccessContract.cs");
        Assert.DoesNotContain("CompiledPhysicalRegionConstraint", compiledRegionAccessSources, StringComparison.Ordinal);
        Assert.Contains("IReadOnlyList<FirmwareRegion> GoverningRegionChain", compiledRegionAccessSources, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "ToCompiledRegionChain(",
            ReadProfileSources(),
            StringComparison.Ordinal);

        string familyNormalizerSources = string.Join(
            Environment.NewLine,
            ReadText("src/NvtFwCombiner.Profiles/FirmwareFamilies/FirmwareFamilyNormalizationException.cs"),
            ReadText("src/NvtFwCombiner.Profiles/FirmwareFamilies/FirmwareMetadataStructureDefinitionResolver.cs"));
        Assert.DoesNotContain("public sealed class FirmwareFamilyNormalizationException", familyNormalizerSources, StringComparison.Ordinal);
        Assert.DoesNotContain("record FirmwareMetadataStructureDefinitionReference", familyNormalizerSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public interface IFirmwareMetadataStructureDefinitionResolver", familyNormalizerSources, StringComparison.Ordinal);

        string imageMapSources = ReadText("src/NvtFwCombiner.Domain/Firmware/FirmwareImageMap.cs");
        Assert.DoesNotContain("public FirmwareImageMap(", imageMapSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public IReadOnlyList<FirmwareMapFactBinding<FirmwareRegionSet>> RegionSetBindings", imageMapSources, StringComparison.Ordinal);
        Assert.DoesNotContain("public IReadOnlyList<FirmwareRegionSet> RegionSets", imageMapSources, StringComparison.Ordinal);

        string metadataDefinitionSources = string.Join(
            Environment.NewLine,
            ReadText("src/NvtFwCombiner.Domain/Firmware/FirmwareMetadataLocator.cs"),
            ReadText("src/NvtFwCombiner.Domain/Firmware/FirmwareMetadataStructureDefinition.cs"),
            ReadText("src/NvtFwCombiner.Domain/Firmware/FirmwareTpFlashHeaderDefinition.cs"),
            ReadText("src/NvtFwCombiner.Domain/Firmware/FirmwareMetadataFieldSeries.cs"));
        foreach (string internalDefinitionType in new[]
                 {
                     "FirmwareMetadataLocator",
                     "FirmwareAbsoluteRangeLocator",
                     "FirmwareRegionRelativeLocator",
                     "FirmwareMarkerSelection",
                     "FirmwareUniqueMarkerSelection",
                     "FirmwareTerminalMarkerSelection",
                     "FirmwareMarkerRelativeLocator",
                     "FirmwareMetadataFieldSelectedBranch",
                     "FirmwareMetadataFieldSelectedLocator",
                     "FirmwareMetadataTypedDefinition",
                     "FirmwareMetadataNamedSpan",
                     "FirmwareTpFlashHeaderStoredAddressSemantics",
                     "FirmwareTpFlashHeaderFieldSemantics",
                     "FirmwareTpFlashHeaderDefinition",
                     "FirmwareMetadataFieldSeriesMember",
                     "FirmwareMetadataFieldSeriesApplicability",
                     "FirmwareMetadataFieldSeries",
                     "FirmwareMetadataFieldGroup",
                 })
        {
            Assert.DoesNotContain($"public abstract record {internalDefinitionType}", metadataDefinitionSources, StringComparison.Ordinal);
            Assert.DoesNotContain($"public sealed record {internalDefinitionType}", metadataDefinitionSources, StringComparison.Ordinal);
            Assert.DoesNotContain($"public abstract class {internalDefinitionType}", metadataDefinitionSources, StringComparison.Ordinal);
            Assert.DoesNotContain($"public sealed class {internalDefinitionType}", metadataDefinitionSources, StringComparison.Ordinal);
        }

        string validationDefinitionSources = ReadText(
            "src/NvtFwCombiner.Domain/Composition/CompiledValidationRequirement.cs");
        foreach (string internalValidationType in new[]
                 {
                     "CompiledValidationFieldReference",
                     "CompiledValidationScalarLiteral",
                     "CompiledValidationIntegerLiteral",
                     "CompiledValidationTextLiteral",
                     "CompiledMetadataValueValidation",
                     "CompiledPidSanityValidation",
                     "CompiledMetadataEqualityValidation",
                     "CompiledRejectMetadataBytePatternValidation",
                     "CompiledViewByteAssertionValidation",
                 })
        {
            Assert.DoesNotContain($"public abstract record {internalValidationType}", validationDefinitionSources, StringComparison.Ordinal);
            Assert.DoesNotContain($"public sealed record {internalValidationType}", validationDefinitionSources, StringComparison.Ordinal);
            Assert.DoesNotContain($"public sealed class {internalValidationType}", validationDefinitionSources, StringComparison.Ordinal);
        }
    }
}
