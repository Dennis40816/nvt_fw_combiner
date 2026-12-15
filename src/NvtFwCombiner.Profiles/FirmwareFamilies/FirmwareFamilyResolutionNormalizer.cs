using System.Text.Json;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Normalization;

namespace NvtFwCombiner.Profiles.FirmwareFamilies;

/// <summary>Normalizes schema-validated v1 family facts into one map-bound Domain definition.</summary>
internal static partial class FirmwareFamilyResolutionNormalizer
{
    /// <summary>Normalizes direct and aliased family facts without inferring maps, workflows, or execution support.</summary>
    internal static FirmwareFamilyResolutionDefinition Normalize(
        FirmwareFamilyDocument document,
        string familyContentHash,
        IFirmwareMetadataStructureDefinitionResolver? metadataDefinitionResolver = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(familyContentHash);
        Dictionary<string, FirmwareFamilyMemberDocument> membersById = IndexUnique(
            document.Members, static member => member.MemberId, "members", "memberId");
        Dictionary<string, FirmwareRegionSet> regionSetsById = NormalizeRegionSets(document.RegionSets);
        Dictionary<string, FirmwareMetadataSet> metadataSetsById = NormalizeMetadataSets(
            document.MetadataSets, metadataDefinitionResolver);
        MapInput[] maps = CreateMaps(document.ImageMaps, membersById);
        Dictionary<string, MapInput> mapsById = maps.ToDictionary(
            static map => map.Document.MapId,
            StringComparer.Ordinal);
        AliasDeclaration[] aliases = CreateAliases(document.FactAliases, mapsById);

        Dictionary<FirmwareMapFactKey, ResolvedFact<FirmwareRegionSet>> regions = ResolvePhysicalFacts(
            maps, aliases, FirmwareFactKind.RegionSet, regionSetsById, static map => map.Document.RegionSetIds);
        Dictionary<FirmwareMapFactKey, ResolvedFact<FirmwareMetadataSet>> metadata = ResolvePhysicalFacts(
            maps, aliases, FirmwareFactKind.MetadataSet, metadataSetsById, static map => map.Document.MetadataSetIds);
        EnsureAllRegionSetsAreBound(regionSetsById, regions.Values);

        Dictionary<string, IReadOnlyDictionary<string, FirmwareMetadataStructure>> structuresByMap =
            MaterializeStructuresByMap(maps, metadata);
        Dictionary<string, FirmwareMapApplicability> mapApplicabilities = NormalizeMapApplicabilities(
            maps, structuresByMap);
        Dictionary<FirmwareMapFactKey, FirmwareFactApplicability> aliasApplicabilities =
            NormalizeAliasApplicabilities(aliases, structuresByMap);

        ValidatePhysicalAliases(
            aliases, mapApplicabilities, structuresByMap, aliasApplicabilities);
        ValidateAliasPredicateDependencies(aliases, aliasApplicabilities, mapsById, metadata);

        FirmwareImageMap[] normalizedMaps = MaterializeMaps(
            maps, regions, metadata, mapApplicabilities, aliasApplicabilities);
        Dictionary<string, FirmwareImageMap> normalizedMapsById = normalizedMaps.ToDictionary(
            static map => map.MapId,
            StringComparer.Ordinal);
        FirmwareMapFactBinding<FirmwareCapabilityFact>[] capabilities = NormalizeCapabilities(
            document.Capabilities, aliases, normalizedMapsById, structuresByMap, aliasApplicabilities);
        FirmwareFamilyRelationship[] familyRelationships = NormalizeFamilyRelationships(
            document.FamilyRelationships ?? [], membersById, normalizedMapsById, structuresByMap);
        FirmwareAbFormatPolicy? abFormatPolicy = NormalizeAbFormatPolicy(document.AbFormatPolicy);

        try
        {
            return new FirmwareFamilyResolutionDefinition(
                document.FamilyId,
                document.FamilyVersion,
                familyContentHash,
                normalizedMaps,
                metadataSetsById.Values,
                capabilities,
                familyRelationships,
                abFormatPolicy,
                NormalizeFullImageMetadataViews(document.FullImageMetadataViews, normalizedMapsById, structuresByMap));
        }
        catch (FirmwareFamilyRelationshipInvariantException exception)
        {
            int index = Array.FindIndex(
                familyRelationships,
                relationship => StringComparer.Ordinal.Equals(
                    relationship.RelationshipId,
                    exception.RelationshipId));
            throw Error($"familyRelationships[{index}]", exception.Message, exception);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            throw Error("$", exception.Message, exception);
        }
    }

    private static FirmwareMapApplicability NormalizeApplicability(
        FirmwareMapApplicabilityDocument document,
        IReadOnlyDictionary<string, FirmwareMetadataStructure> selectedStructures,
        string path)
    {
        FirmwareMetadataPredicate[] predicates = NormalizePredicates(document.MetadataPredicates, selectedStructures, path);

        return TranslateInvariant(path, () => new FirmwareMapApplicability(
                document.MemberIds,
                document.ModeIds,
                NormalizeTopology(document.TopologyRequirement, $"{path}.topologyRequirement"),
                ReadInt64(document.CapacityBytes, $"{path}.capacityBytes"),
                document.CommonFirmwareCategoryIds,
                predicates,
                NormalizeCommonFirmwareVersion(document.CommonFirmwareVersionFrom, path)));
    }

    private static CommonFirmwareVersion? NormalizeCommonFirmwareVersion(string? text, string path)
    {
        return text is null
            ? null
            : CommonFirmwareVersion.TryParse(text, out CommonFirmwareVersion version) && text == version.ToString()
                ? version
                : throw Error($"{path}.commonFirmwareVersionFrom", "Expected canonical MAJOR.MINOR.PATCH byte components.");
    }

    private static FirmwareFactApplicability NormalizeFactApplicability(
        FirmwareAliasApplicabilityDocument document,
        IReadOnlyDictionary<string, FirmwareMetadataStructure> selectedStructures,
        string path)
    {
        FirmwareMetadataPredicate[] predicates = NormalizePredicates(document.MetadataPredicates, selectedStructures, path);

        return TranslateInvariant(path, () => new FirmwareFactApplicability(
                document.ModeIds,
                NormalizeTopology(document.TopologyRequirement, $"{path}.topologyRequirement"),
                ReadInt64(document.CapacityBytes, $"{path}.capacityBytes"),
                document.CommonFirmwareCategoryIds,
                predicates));
    }

    private static FirmwareMetadataPredicate[] NormalizePredicates(
        IReadOnlyList<FirmwareMetadataPredicateDocument>? documents,
        IReadOnlyDictionary<string, FirmwareMetadataStructure> structures, string path)
    {
        return NormalizeItems(documents ?? [], $"{path}.metadataPredicates",
            (predicate, predicatePath) => NormalizePredicate(predicate, structures, predicatePath));
    }

    private static FirmwareMetadataPredicate NormalizePredicate(
        FirmwareMetadataPredicateDocument document,
        IReadOnlyDictionary<string, FirmwareMetadataStructure> selectedStructures,
        string path)
    {
        if (!selectedStructures.TryGetValue(
            document.MetadataStructureId,
            out FirmwareMetadataStructure? structure))
        {
            throw Error(
                $"{path}.metadataStructureId",
                $"Structure '{document.MetadataStructureId}' is not selected by this image map.");
        }

        FirmwareMetadataField? field = structure.Fields.FirstOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.FieldId, document.FieldId)) ?? throw Error(
                $"{path}.fieldId",
                $"Field '{document.FieldId}' does not exist in structure '{structure.StructureId}'.");
        IReadOnlyList<System.Text.Json.JsonElement> expectedDocuments = document.ExpectedValues;
        FirmwareMetadataValue[] expectedValues = NormalizeItems(
            expectedDocuments,
            $"{path}.expectedValues",
            (expected, expectedPath) => NormalizeExpectedValue(expected, field, expectedPath));

        FirmwareMetadataPredicateOperator comparison = document.Operator switch
        {
            "equals" => FirmwareMetadataPredicateOperator.Equal,
            "not-equals" => FirmwareMetadataPredicateOperator.NotEqual,
            "one-of" => FirmwareMetadataPredicateOperator.OneOf,
            _ => throw Error($"{path}.operator", "Unknown metadata predicate operator."),
        };

        return TranslateInvariant(path, () => new FirmwareMetadataPredicate(
                document.MetadataStructureId,
                document.FieldId,
                comparison,
                expectedValues));
    }

    private static void ValidateMemberReferences(
        IReadOnlyList<string> memberIds,
        IReadOnlyDictionary<string, FirmwareFamilyMemberDocument> membersById,
        string path)
    {
        foreach (string memberId in memberIds)
        {
            if (!membersById.ContainsKey(memberId))
            {
                throw Error(path, $"Unknown family member '{memberId}'.");
            }
        }
    }

    private static Dictionary<string, T> IndexUnique<T>(
        IReadOnlyList<T> values,
        Func<T, string> idSelector,
        string path,
        string idProperty)
        where T : class
    {
        Dictionary<string, T> indexed = new(StringComparer.Ordinal);
        for (int index = 0; index < values.Count; index++)
        {
            T value = values[index];
            string id = idSelector(value);
            if (!indexed.TryAdd(id, value))
            {
                throw Error($"{path}[{index}].{idProperty}", $"Duplicate identifier '{id}'.");
            }
        }

        return indexed;
    }

    private static TResult[] NormalizeItems<TSource, TResult>(
        IReadOnlyList<TSource> values,
        string path,
        Func<TSource, string, TResult> normalize)
    {
        TResult[] normalized = new TResult[values.Count];
        for (int index = 0; index < values.Count; index++)
        {
            normalized[index] = normalize(values[index], $"{path}[{index}]");
        }

        return normalized;
    }

    private static T TranslateInvariant<T>(string path, Func<T> factory)
    {
        try
        {
            return factory();
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            throw Error(path, exception.Message, exception);
        }
    }

    private static void TranslateInvariant(string path, Action action)
    {
        _ = TranslateInvariant(path, () =>
        {
            action();
            return true;
        });
    }

    private static FirmwareFamilyNormalizationException Error(
        string path,
        string message,
        Exception? innerException = null)
    {
        return innerException is null
            ? new FirmwareFamilyNormalizationException(path, message)
            : new FirmwareFamilyNormalizationException(path, message, innerException);
    }

    private static TopologyRequirement NormalizeTopology(
        FirmwareTopologyRequirementDocument document,
        string path)
    {
        return document.Kind switch
        {
            "none" => TopologyRequirement.NoTopologyConstraint(),
            "single" => TopologyRequirement.RequireSingleChip(),
            "cascade" => TopologyRequirement.RequireCascade(
                ReadInt32(document.MinimumChipCount!.Value, $"{path}.minimumChipCount"),
                document.MaximumChipCount is { } maximum
                    ? ReadInt32(maximum, $"{path}.maximumChipCount")
                    : null),
            "exact-count" => TopologyRequirement.RequireExactCount(
                ReadInt32(document.ChipCount!.Value, $"{path}.chipCount")),
            _ => throw Error($"{path}.kind", "Unknown topology requirement kind."),
        };
    }

    private static FirmwareMetadataValue NormalizeExpectedValue(
        JsonElement document,
        FirmwareMetadataField field,
        string path)
    {
        FirmwareMetadataValue value = field.Encoding switch
        {
            FirmwareMetadataEncoding.Bytes => FirmwareMetadataValue.FromBytes(
                ParseHex(ReadString(document, path), path)),
            FirmwareMetadataEncoding.PrintableAscii => FirmwareMetadataValue.FromText(
                ReadString(document, path)),
            FirmwareMetadataEncoding.UnsignedInteger => FirmwareMetadataValue.FromUnsignedInteger(
                ReadUInt64(document, path)),
            FirmwareMetadataEncoding.SignedInteger => FirmwareMetadataValue.FromSignedInteger(
                ReadInt64(document, path)),
            _ => throw Error(path, "Unknown metadata field encoding."),
        };

        return !field.CanRepresent(value) ? throw Error(path, $"Value is not representable by metadata field '{field.FieldId}'.") : value;
    }

    private static long ReadInt64(JsonElement value, string path)
    {
        return TranslateInvariant(path, () => (long)ContractJsonValueReader.ReadInteger(value));
    }

    private static int ReadInt32(JsonElement value, string path)
    {
        return TranslateInvariant(path, () => (int)ContractJsonValueReader.ReadInteger(value));
    }

    private static ulong ReadUInt64(JsonElement value, string path)
    {
        return TranslateInvariant(path, () => (ulong)ContractJsonValueReader.ReadInteger(value));
    }

    private static string ReadString(JsonElement value, string path)
    {
        return TranslateInvariant(path, () => ContractJsonValueReader.ReadString(value));
    }

    private static byte[] ParseHex(string value, string path)
    {
        return TranslateInvariant(path, () => ContractJsonValueReader.ParseCanonicalHex(value));
    }

    private static Dictionary<string, FirmwareRegionSet> NormalizeRegionSets(
        IReadOnlyList<FirmwareRegionSetDocument> documents)
    {
        Dictionary<string, FirmwareRegionSetDocument> documentsById = IndexUnique(
            documents,
            static document => document.RegionSetId,
            "regionSets",
            "regionSetId");
        Dictionary<string, FirmwareRegionSet> normalized = new(StringComparer.Ordinal);
        foreach ((string regionSetId, FirmwareRegionSetDocument document) in documentsById)
        {
            string path = $"regionSets[{regionSetId}]";
            FirmwareRegion[] regions = NormalizeItems(document.Regions, $"{path}.regions", NormalizeRegion);
            Dictionary<string, FirmwareRegionTemplate> templates = NormalizeRegionTemplates(document.RegionTemplates ?? [], path);
            FirmwareRegionInstance[] instances = NormalizeRegionInstances(document.RegionInstances ?? [], templates, path);
            TranslateInvariant(path, () => normalized.Add(
                regionSetId,
                new FirmwareRegionSet(
                    regionSetId,
                    document.AddressSpaceId,
                    regions,
                    document.EvidenceRefs,
                    templates.Values,
                    instances)));
        }

        return normalized;
    }

    private static Dictionary<string, FirmwareRegionTemplate> NormalizeRegionTemplates(
        IReadOnlyList<FirmwareRegionTemplateDocument> documents,
        string regionSetPath)
    {
        Dictionary<string, FirmwareRegionTemplateDocument> documentsById = IndexUnique(
            documents,
            static document => document.TemplateId,
            $"{regionSetPath}.regionTemplates",
            "templateId");
        Dictionary<string, FirmwareRegionTemplate> normalized = new(StringComparer.Ordinal);
        foreach ((string templateId, FirmwareRegionTemplateDocument document) in documentsById)
        {
            string path = $"{regionSetPath}.regionTemplates[{templateId}]";
            FirmwareRegion[] regions = NormalizeItems(document.Regions, $"{path}.regions", NormalizeRegion);
            TranslateInvariant(path, () => normalized.Add(
                templateId,
                new FirmwareRegionTemplate(
                    templateId,
                    ReadInt64(document.CapacityBytes, $"{path}.capacityBytes"),
                    regions)));
        }

        return normalized;
    }

    private static FirmwareRegionInstance[] NormalizeRegionInstances(
        IReadOnlyList<FirmwareRegionInstanceDocument> documents,
        Dictionary<string, FirmwareRegionTemplate> templates,
        string regionSetPath)
    {
        Dictionary<string, FirmwareRegionInstanceDocument> documentsById = IndexUnique(
            documents,
            static document => document.InstanceId,
            $"{regionSetPath}.regionInstances",
            "instanceId");
        FirmwareRegionInstance[] instances = new FirmwareRegionInstance[documentsById.Count];
        int index = 0;
        foreach ((string instanceId, FirmwareRegionInstanceDocument document) in documentsById)
        {
            string path = $"{regionSetPath}.regionInstances[{instanceId}]";
            if (!templates.TryGetValue(document.TemplateId, out FirmwareRegionTemplate? template))
            {
                throw Error(
                    $"{path}.templateId",
                    $"Unknown region template '{document.TemplateId}'.");
            }

            IReadOnlyList<FirmwareRegionIdBindingDocument> bindingDocuments = document.ResolvedRegionIds;
            Dictionary<string, FirmwareRegionIdBindingDocument> bindings = IndexUnique(
                bindingDocuments,
                static binding => binding.TemplateRegionId,
                $"{path}.resolvedRegionIds",
                "templateRegionId");
            Dictionary<string, string> resolvedIds = bindings.ToDictionary(
                static pair => pair.Key,
                static pair => pair.Value.ResolvedRegionId,
                StringComparer.Ordinal);

            instances[index++] = TranslateInvariant(path, () => new FirmwareRegionInstance(
                instanceId,
                template,
                ReadInt64(document.BaseOffset, $"{path}.baseOffset"),
                document.ParentRegionId,
                resolvedIds));
        }

        return instances;
    }

    private static FirmwareRegion NormalizeRegion(FirmwareRegionDocument document, string path)
    {
        return TranslateInvariant(path, () => new FirmwareRegion(
                document.RegionId,
                document.ParentRegionId,
                FirmwareRegion.ParseOwner(document.Owner) ?? throw Error($"{path}.owner", "Unknown firmware region owner."),
                FirmwareRegion.ParseKind(document.Kind) ?? throw Error($"{path}.kind", "Unknown firmware region kind."),
                NormalizeRange(document.Range, $"{path}.range"),
                FirmwareRegion.ParseWriteConstraint(document.WriteConstraint) ?? throw Error($"{path}.writeConstraint", "Unknown firmware write constraint."),
                ReadInt32(document.Alignment, $"{path}.alignment")));
    }
}
