using System.Text;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Firmware;

public sealed partial class FirmwareFamilyResolutionDefinition
{
    public sealed partial class ResolvedFirmwareImageMap
    {
        private const string LegacyResolutionFingerprintFormat =
            "nfc.resolved-firmware-map.v1";
        private const string TypedMetadataResolutionFingerprintFormat =
            "nfc.resolved-firmware-map.v2";

        private static string CalculateResolutionFingerprint(ResolvedFirmwareImageMap resolvedMap)
        {
            bool includesTypedMetadata = resolvedMap.ResolvedMetadataStructures.Any(
                static structure =>
                    structure.StructureDefinition.Definition.TypedDefinition is not null);
            var builder = new StringBuilder();
            AppendField(
                builder,
                "format",
                includesTypedMetadata
                    ? TypedMetadataResolutionFingerprintFormat
                    : LegacyResolutionFingerprintFormat);
            AppendField(builder, "family.id", resolvedMap.FamilyId);
            AppendField(builder, "family.version", resolvedMap.FamilyVersion);
            AppendField(builder, "family.content-hash", resolvedMap.FamilyContentHash);
            AppendMap(builder, resolvedMap);
            AppendTopology(builder, resolvedMap.TopologySelection);
            if (resolvedMap.CommonFirmwareVersion is { } commonVersion)
            { AppendField(builder, "selection.common-firmware-version", commonVersion.ToString()); }
            AppendArtifacts(builder, resolvedMap.ArtifactIdentities);
            AppendMetadataStructures(
                builder,
                resolvedMap.ResolvedMetadataStructures,
                includesTypedMetadata);
            AppendPredicateOutcomes(builder, resolvedMap.PredicateOutcomes);
            AppendFactProvenance(builder, resolvedMap.FactProvenance);

            return CanonicalSha256.Compute(Encoding.UTF8.GetBytes(builder.ToString()));
        }

        private static void AppendMap(StringBuilder builder, ResolvedFirmwareImageMap resolvedMap)
        {
            FirmwareImageMap map = resolvedMap.ImageMap;
            AppendField(builder, "map.id", map.MapId);
            AppendField(builder, "map.address-space", map.AddressSpaceId);
            AppendEnum(builder, "map.coverage-policy", map.CoveragePolicy);
            AppendCommonFirmwareVersionFrom(builder, "map.applicability",
                map.Applicability.CommonFirmwareVersionFrom);
            AppendStringList(builder, "map.evidence", map.EvidenceRefs);
            AppendField(builder, "selection.member", resolvedMap.MemberId);
            AppendField(builder, "selection.mode", resolvedMap.ModeId);
            AppendInteger(builder, "selection.capacity", resolvedMap.CapacityBytes);
        }

        private static void AppendTopology(StringBuilder builder, TopologySelection? selection)
        {
            AppendInteger(builder, "selection.topology.present", selection is null ? 0 : 1);
            if (selection is null)
            {
                return;
            }

            AppendInteger(builder, "selection.topology.chip-count", selection.ChipCount);
            AppendField(builder, "selection.topology.label", selection.Label);
            AppendEnum(builder, "selection.topology.source", selection.Source);
            AppendField(builder, "selection.topology.source-id", selection.SourceId);
        }

        private static void AppendArtifacts(
            StringBuilder builder,
            IReadOnlyList<FirmwareArtifactIdentity> identities)
        {
            AppendList(builder, "artifact", identities, AppendArtifactIdentity);
        }

        internal static void AppendMetadataStructures(
            StringBuilder builder,
            IReadOnlyList<FirmwareResolvedMetadataStructure> structures,
            bool includeDefinitionIdentity)
        {
            AppendList(builder, "metadata-structure", structures, (writer, prefix, structure) =>
            {
                FirmwareMetadataLocatorOutcome locator = structure.LocatorOutcome;
                FirmwareDecodedMetadataStructure decoded = structure.DecodedStructure;
                AppendField(writer, $"{prefix}.map-id", structure.MapId);
                AppendArtifactIdentity(writer, $"{prefix}.artifact", structure.ArtifactIdentity);
                AppendEnum(writer, $"{prefix}.locator.kind", locator.LocatorKind);
                AppendAddressedRange(writer, $"{prefix}.locator.range", locator.ResolvedRange);
                AppendNullableInteger(writer, $"{prefix}.locator.marker-match-count",
                    locator.MarkerMatchCount);
                AppendNullableInteger(writer, $"{prefix}.locator.selected-marker-start",
                    locator.SelectedMarkerStart);
                if (locator.UsesNvtEndFlagFallback)
                {
                    AppendField(writer, $"{prefix}.locator.nvt-end-flag-fallback", "true");
                }
                if (includeDefinitionIdentity)
                {
                    AppendField(writer, $"{prefix}.definition.binding-id",
                        structure.StructureDefinition.StructureId);
                    AppendField(writer, $"{prefix}.definition.logical-id",
                        structure.StructureDefinition.Definition.DefinitionId);
                    AppendEnum(writer, $"{prefix}.definition.kind",
                        structure.StructureDefinition.Definition.StructureKind);
                    AppendList(writer, $"{prefix}.field", structure.Fields,
                        static (target, key, field) =>
                        {
                            AppendField(target, $"{key}.id", field.Field.FieldId);
                            AppendEnum(target, $"{key}.applicability", field.Applicability);
                        });
                }

                AppendField(writer, $"{prefix}.decoded.artifact-id", decoded.ArtifactBindingId);
                AppendField(writer, $"{prefix}.decoded.structure-id", decoded.MetadataStructureId);
                FirmwareDecodedMetadataFact[] facts =
                    [.. decoded.Facts.OrderBy(static fact => fact.FieldId, StringComparer.Ordinal)];
                AppendList(writer, $"{prefix}.decoded.fact", facts, static (target, key, fact) =>
                {
                    AppendField(target, $"{key}.artifact-id", fact.ArtifactBindingId);
                    AppendField(target, $"{key}.structure-id", fact.MetadataStructureId);
                    AppendField(target, $"{key}.field-id", fact.FieldId);
                    AppendMetadataValue(target, $"{key}.value", fact.Value);
                });

                if (decoded.Relations.Count > 0)
                {
                    FirmwareDecodedMetadataRelation[] relations =
                    [
                        .. decoded.Relations.OrderBy(
                            static relation => relation.RelationId,
                            StringComparer.Ordinal),
                    ];
                    AppendList(writer, $"{prefix}.decoded.relation", relations,
                        static (target, key, relation) =>
                        {
                            AppendField(target, $"{key}.id", relation.RelationId);
                            AppendEnum(target, $"{key}.kind", relation.Kind);
                            AppendField(target, $"{key}.source-field-id", relation.SourceFieldId);
                            AppendField(target, $"{key}.related-field-id", relation.RelatedFieldId);
                            AppendInteger(target, $"{key}.satisfied", relation.IsSatisfied ? 1 : 0);
                        });
                }
            });
        }

        private static void AppendPredicateOutcomes(
            StringBuilder output,
            IReadOnlyList<FirmwareMetadataPredicateOutcome> outcomes)
        {
            FirmwareMetadataPredicateOutcome[] ordered = [.. outcomes];
            Array.Sort(ordered,
                static (left, right) => ComparePredicates(left.Predicate, right.Predicate));
            AppendList(output, "predicate", ordered, static (builder, prefix, outcome) =>
            {
                FirmwareMetadataPredicate predicate = outcome.Predicate;
                AppendField(builder, $"{prefix}.structure-id", predicate.MetadataStructureId);
                AppendField(builder, $"{prefix}.field-id", predicate.FieldId);
                AppendEnum(builder, $"{prefix}.comparison", predicate.Comparison);
                AppendMetadataValueList(builder, $"{prefix}.expected", predicate.ExpectedValues);
                AppendEnum(builder, $"{prefix}.result", outcome.Result);
                AppendNullableMetadataValue(builder, $"{prefix}.actual", outcome.ActualValue);
            });
        }

        private static void AppendArtifactIdentity(
            StringBuilder builder,
            string prefix,
            FirmwareArtifactIdentity identity)
        {
            AppendField(builder, $"{prefix}.id", identity.ArtifactId);
            AppendField(builder, $"{prefix}.sha256", identity.Sha256);
            AppendInteger(builder, $"{prefix}.length", identity.LengthBytes);
        }

        private static void AppendAddressedRange(
            StringBuilder builder,
            string prefix,
            FirmwareAddressedRange addressedRange)
        {
            AppendField(builder, $"{prefix}.address-space", addressedRange.AddressSpaceId);
            AppendInteger(builder, $"{prefix}.start", addressedRange.Range.Start);
            AppendInteger(builder, $"{prefix}.length", addressedRange.Range.Length);
        }
    }
}
