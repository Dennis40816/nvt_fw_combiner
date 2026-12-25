
namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ProfileBoundaryTests
{
    // ic-targets holds the IC families that exist only in the built tree.
    private static readonly string[] IcSourceFolders = ["ic-files", "ic-targets"];

    /// <summary>Workflow labels may remain wire tokens, but cannot survive as normalized or compiled semantic types.</summary>
    [Fact]
    public void NormalizedProfilePoliciesUseOneProfilesRepresentation()
    {
        Assert.DoesNotContain(
            "NormalDpExtractWithWarningLengthRule",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "NormalDpExtractWithWarning",
            ReadDomainSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "TpMaximum256KLengthRule",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "DeclaredPrefixWithWarningLengthRule",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileLengthRuleKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileInputNormalizationKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileCapacityKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileInitializerKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileViewSelectorKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileScalarLiteralKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileValidationKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileCompilationContextKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileProcessorKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileInvalidCharacterPolicy",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileOutputArtifactType",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileOutputTokenSourceKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileOutputTokenMissingPolicy",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileValidationStage",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileValidationSeverity",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileMetadataComparison",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileRejectedBytePattern",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileScalarWidth",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileScalarByteOrder",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "enum TransformAddendSourceKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfilePromotionStage",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileBlockerKind",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileSlotCardinality",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileArtifactClass",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompositionProfileInstancePolicy",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "internal abstract record CompositionProfileInputNormalization",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "internal sealed record NoInputNormalization",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "internal sealed record PadShorterInputNormalization",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "internal sealed record TruncateCtrlRamInputNormalization",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "MapInputNormalization",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "MapPromotionStage",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "MapPromotionBlocker",
            ReadProfileSources(),
            StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "V2",
            "CompositionProfilePromotion.cs")));

        string bootstrap = ReadBootstrapSources();
        Assert.DoesNotContain("CompositionProfilePromotionStage", bootstrap, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileSlotCardinality", bootstrap, StringComparison.Ordinal);
    }

    /// <summary>Zero-caller Domain compatibility policy and resolution helpers cannot return.</summary>
    [Fact]
    public void DeadDomainProfileCompatibilitySurfaceStaysDeleted()
    {
        string domain = ReadDomainSources();

        Assert.DoesNotContain("public enum RegionWritePolicy", domain, StringComparison.Ordinal);
        Assert.DoesNotContain("public enum RegionAtomicity", domain, StringComparison.Ordinal);
        Assert.DoesNotContain("GetMapResolutionStructuresForMap", domain, StringComparison.Ordinal);
        Assert.DoesNotContain("RequiredArtifactBindingIds", domain, StringComparison.Ordinal);
        Assert.DoesNotContain("ResolveMapWithin(", domain, StringComparison.Ordinal);
        Assert.DoesNotContain("ResolveMapWithinForSelection(", domain, StringComparison.Ordinal);
    }

    /// <summary>Verifies the legacy typed profile model and its synthetic fixture cannot return.</summary>
    [Fact]
    public void LegacyTypedProfileModelsStayDeleted()
    {

        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInReplaceProfiles.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInReplaceProfiles.Synthetic.cs")));
        Assert.DoesNotContain("synthetic-dp-replace", ReadProfileSources(), StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-ctrlram-replace", ReadProfileSources(), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "CompositionProfileDefinition.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "tests",
            "NvtFwCombiner.TestSupport",
            "SyntheticReplaceProfiles.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInReplaceProfiles.DpPerspective.cs")));
    }

    /// <summary>Retired C# Standard Merge declarations cannot return beside the IC source.</summary>
    [Fact]
    public void StandardMergeRetiresLegacyCSharpProfiles()
    {
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInStandardMergeProfiles.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInStandardMergeProfiles.GenFlash.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "BuiltInStandardMergeProfiles.DpPerspective.cs")));

        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "SyntheticCompositionProfiles.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "tests",
            "NvtFwCombiner.TestSupport",
            "SyntheticStandardMergeProfile.cs")));
    }

    /// <summary>Guards AB display and naming against reintroducing IC- or metadata-specific C# layout routing.</summary>
    [Fact]
    public void AbExecutionReadsDeclaredCmiRegionsWithoutInformationalMetadataRouting()
    {
        string outputNaming = ReadText("src/NvtFwCombiner.Application/Composition/CompiledOutputNameResolver.BankFields.cs");
        string versionDecoder = ReadText(
            "src/NvtFwCombiner.Application/InputInspection/CompiledInputArtifactObservationService.cs");
        string inputProjection = ReadText(
            "src/NvtFwCombiner.Application/Authoring/CompiledAuthoringWorkflow.Selection.cs");
        string topologyValidation = ReadText("src/NvtFwCombiner.Application/Composition/CompositionRunService.AbMergeTopology.cs");
        string topologyOwner = ReadText("src/NvtFwCombiner.Application/Composition/AbMergeTopologyAdmission.cs");
        string formatAdmission = ReadText("src/NvtFwCombiner.Application/Composition/AbMergeFormatAdmission.cs");
        string executionAdapter = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");

        Assert.Contains(".ObservedVersions", outputNaming, StringComparison.Ordinal);
        Assert.DoesNotContain("DecodeDpRegion", outputNaming, StringComparison.Ordinal);
        Assert.DoesNotContain("DecodeTp", outputNaming, StringComparison.Ordinal);
        Assert.Contains("Provenance.PhysicalContext.Geometry.Regions", versionDecoder, StringComparison.Ordinal);
        Assert.DoesNotContain("GenFlashVersionCatalog", outputNaming, StringComparison.Ordinal);
        Assert.DoesNotContain("TryReadCmiDpCode", outputNaming, StringComparison.Ordinal);
        Assert.DoesNotContain("GenFlashVersionCatalog", inputProjection, StringComparison.Ordinal);
        Assert.DoesNotContain("TryReadCmiDpCode", inputProjection, StringComparison.Ordinal);
        string observedMetadataConsumers = outputNaming + inputProjection + topologyValidation + topologyOwner + versionDecoder;
        Assert.DoesNotContain("ProductId", observedMetadataConsumers, StringComparison.Ordinal);
        Assert.DoesNotContain(".Pid", observedMetadataConsumers, StringComparison.Ordinal);
        Assert.DoesNotContain("CommonFw", observedMetadataConsumers, StringComparison.Ordinal);
        Assert.DoesNotContain("CompiledComposition.IcId", topologyValidation, StringComparison.Ordinal);
        Assert.DoesNotContain("NT51950", executionAdapter, StringComparison.Ordinal);
        Assert.DoesNotContain("NT51951", executionAdapter, StringComparison.Ordinal);
        string inspector = ReadText("src/NvtFwCombiner.Application/InputInspection/CompiledInputArtifactInspectionService.cs");
        Assert.Equal(1, CountOccurrences(inspector, "FirmwareConfigChipCountDiagnostics.AssessPositive("));
        Assert.DoesNotContain("FirmwareConfigChipCountDiagnostics.AssessPositive(", topologyOwner, StringComparison.Ordinal);
        Assert.Contains("tpA.ChipCount", topologyOwner, StringComparison.Ordinal);
        Assert.Contains("tpB.ChipCount", topologyOwner, StringComparison.Ordinal);
        Assert.Contains("a.AcceptedPair", topologyValidation, StringComparison.Ordinal);
        Assert.Contains("countA!.Value != countB!.Value", topologyOwner, StringComparison.Ordinal);
        Assert.DoesNotContain("CompiledComposition.IcId", topologyOwner, StringComparison.Ordinal);
        Assert.Contains("AbMergeTopologyAdmission.AssessAcceptedPair(", topologyValidation, StringComparison.Ordinal);
        Assert.Contains("AbMergeTopologyAdmission.AssessCommonAcceptedPair(", formatAdmission, StringComparison.Ordinal);

    }

    /// <summary>Locks ADR 0035 to the canonical 950/951 relocation and import ownership.</summary>
    [Fact]
    public void Nt51950AndNt51951AdrMatchesCanonicalExecutionOwnership()
    {
        string adr = ReadText("docs/adr/0035-ab-topology-operator-selection.md");
        string contract = ReadText(
            "docs/architecture/nt51950-nt51951-ab-code-contract.md");

        Assert.Contains(
            "canonical execution amended for `0.10.x` issue #190",
            adr,
            StringComparison.Ordinal);
        Assert.Contains(
            "relocates only the TPB DIFF stored BIN-start field",
            adr,
            StringComparison.Ordinal);
        Assert.Contains(
            "imports only those three fields into the output",
            adr,
            StringComparison.Ordinal);
        Assert.Contains(
            "host imports only those",
            contract,
            StringComparison.Ordinal);
        Assert.Contains(
            "three four-byte fields",
            contract,
            StringComparison.Ordinal);
        Assert.DoesNotContain("TPB ILM/DLM/DIFF addend", adr, StringComparison.Ordinal);
        Assert.DoesNotContain("all three TPB relocations", adr, StringComparison.Ordinal);
    }

    /// <summary>Verifies retired DP Perspective C# facts cannot become a second oracle beside IC declarations.</summary>
    [Fact]
    public void DpPerspectiveFactsStayOwnedByTrustedV2Profiles()
    {
        string registration = ReadInfrastructureCompositionSources();
        string display = string.Concat(
            ReadText("src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.cs"),
            ReadText("src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.Banks.cs"));

        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles",
            "DpPerspectiveCatalog.cs")));
        Assert.DoesNotContain("BuiltInReplaceProfiles", registration, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Root.FullName,
            "src/NvtFwCombiner.Application/Authoring/DpReplaceAuthoringExperience.cs")));
        Assert.Contains("plan.OrderedOperations", display, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "CompositionMemoryProjection.Replace.Dp.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "CompositionPlanningAdapter.Replace.Planning.cs")));
        Assert.DoesNotContain("GetDpReplaceRegions", ReadBootstrapSources(), StringComparison.Ordinal);
        Assert.DoesNotContain("DpPerspectiveCatalog", ReadBootstrapSources(), StringComparison.Ordinal);
    }
    /// <summary>Partial family vocabulary cannot expand back into role-specific runtime forms.</summary>
    [Fact]
    public void FamilyRelationshipsRetainExactlyTwoRuntimeForms()
    {
        string contract = ReadText(
            "src/NvtFwCombiner.Contracts/Firmware/FirmwareFamilyDocument.cs");
        string domain = ReadText(
            "src/NvtFwCombiner.Domain/Firmware/FirmwareFamilyRelationship.cs");
        string normalizer = ReadText(
            "src/NvtFwCombiner.Profiles/FirmwareFamilies/FirmwareFamilyResolutionNormalizer.Relationships.cs");
        string relationshipSchema = ReadText(
            "docs/contracts/firmware-family-v1-relations.schema.json");
        string tpHeaderSchema = ReadText(
            "docs/contracts/firmware-family-v1.1-tp-header.schema.json");
        string productionFamilyJson = string.Join(
            Environment.NewLine,
            IcSourceFolders
                .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Root.FullName, "profiles", folder), "*.yaml", SearchOption.AllDirectories))
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText)).Replace("\\\"", "\"", StringComparison.Ordinal);

        Assert.Contains(
            "FirmwarePerfectFamilyRelationshipDocument",
            contract,
            StringComparison.Ordinal);
        Assert.Contains(
            "FirmwareSharedFactRelationshipDocument",
            contract,
            StringComparison.Ordinal);
        Assert.Contains(
            "sealed class PerfectFamilyRelationship",
            domain,
            StringComparison.Ordinal);
        Assert.Contains(
            "sealed class SharedFactRelationship",
            domain,
            StringComparison.Ordinal);
        Assert.Contains(
            "NormalizeSharedFactRelationship",
            normalizer,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "FirmwareFamilyRelationshipKind",
            domain + normalizer,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "FirmwareInitialCodeSharedFamilyRelationshipDocument",
            contract + normalizer,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "FirmwareTpSharedFamilyRelationshipDocument",
            contract + normalizer,
            StringComparison.Ordinal);
        Assert.DoesNotMatch(
            "\"relationshipKind\"\\s*:\\s*\"(?:initial-code-shared-family|tp-shared-family)\"",
            relationshipSchema + tpHeaderSchema + productionFamilyJson);
        Assert.DoesNotContain(
            "\"sharedRegionIds\"",
            relationshipSchema + tpHeaderSchema + productionFamilyJson,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "\"metadataDefinitionIds\"",
            relationshipSchema + tpHeaderSchema + productionFamilyJson,
            StringComparison.Ordinal);
    }
}
