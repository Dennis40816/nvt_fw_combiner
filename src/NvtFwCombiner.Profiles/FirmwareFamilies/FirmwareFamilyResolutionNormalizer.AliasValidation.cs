using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.FirmwareFamilies;

internal static partial class FirmwareFamilyResolutionNormalizer
{
    private static FirmwareMapFactBinding<FirmwareCapabilityFact>[] NormalizeCapabilities(
        IReadOnlyList<FirmwareCapabilityFactDocument> documents,
        IReadOnlyList<AliasDeclaration> aliases,
        Dictionary<string, FirmwareImageMap> mapsById,
        Dictionary<string, IReadOnlyDictionary<string, FirmwareMetadataStructure>> structuresByMap,
        Dictionary<FirmwareMapFactKey, FirmwareFactApplicability> aliasApplicabilities)
    {
        Dictionary<FirmwareMapFactKey, FirmwareCapabilityFact> direct = [];
        Dictionary<FirmwareMapFactKey, FirmwareFactApplicability> applications = [];
        for (int index = 0; index < documents.Count; index++)
        {
            FirmwareCapabilityFactDocument document = documents[index];
            string path = $"capabilities[{index}]";

            FirmwareImageMap map = mapsById.TryGetValue(document.MapId, out FirmwareImageMap? candidate)
                ? candidate
                : throw Error($"{path}.mapId", $"Unknown image map '{document.MapId}'.");
            if (!map.Applicability.MemberIds.Contains(document.MemberId, StringComparer.Ordinal))
            {
                throw Error(
                    $"{path}.memberId",
                    $"Member '{document.MemberId}' is not selected by image map '{document.MapId}'.");
            }

            IReadOnlyDictionary<string, FirmwareMetadataStructure> structures = structuresByMap[document.MapId];
            FirmwareFactApplicability applicability = NormalizeFactApplicability(
                document.Applicability, structures, $"{path}.applicability");
            if (!FirmwareFactApplicabilityRelations.IsSatisfiable(applicability, structures))
            {
                throw Error($"{path}.applicability", "Capability applicability is unsatisfiable.");
            }
            ValidateCapabilityContainment(applicability, map, structures, $"{path}.applicability");
            FirmwareCapabilityState state = document.State switch
            {
                "confirmed-present" => FirmwareCapabilityState.ConfirmedPresent,
                "confirmed-absent" => FirmwareCapabilityState.ConfirmedAbsent,
                "unknown" => FirmwareCapabilityState.Unknown,
                _ => throw Error($"{path}.state", "Unknown capability state."),
            };
            FirmwareCapabilityFact value = new(
                document.CapabilityFactId,
                document.CapabilityId,
                state,
                document.Reason,
                document.EvidenceRefs);
            FirmwareMapFactKey key = new(
                document.MemberId,
                document.MapId,
                FirmwareFactKind.Capability,
                document.CapabilityFactId);
            if (!direct.TryAdd(key, value))
            {
                throw Error(path, $"Duplicate direct capability fact '{DescribeKey(key)}'.");
            }
            applications.Add(key, applicability);
        }

        Dictionary<FirmwareMapFactKey, AliasDeclaration> capabilityAliases = aliases
            .Where(static alias => alias.TargetKey.FactKind == FirmwareFactKind.Capability)
            .ToDictionary(static alias => alias.TargetKey);
        Dictionary<FirmwareMapFactKey, ResolvedFact<FirmwareCapabilityFact>> resolved =
            ResolveFacts(direct, capabilityAliases, direct.Keys.Concat(capabilityAliases.Keys));

        foreach (AliasDeclaration alias in capabilityAliases.Values)
        {
            applications.Add(alias.TargetKey, aliasApplicabilities[alias.TargetKey]);
        }

        foreach (AliasDeclaration alias in capabilityAliases.Values)
        {
            FirmwareFactApplicability aliasApplicability = applications[alias.TargetKey];
            FirmwareFactApplicability sourceApplicability = applications[alias.SourceKey];
            ValidateSharedPredicateStructures(
                alias,
                aliasApplicability,
                sourceApplicability,
                structuresByMap);
            ValidateCapabilityContainment(
                aliasApplicability,
                mapsById[alias.TargetKey.MapId],
                structuresByMap[alias.TargetKey.MapId],
                $"{alias.Path}.applicability");
            if (!FirmwareFactApplicabilityRelations.IsContainedBy(
                    aliasApplicability,
                    sourceApplicability,
                    structuresByMap[alias.TargetKey.MapId]))
            {
                throw Error(
                    $"{alias.Path}.applicability",
                    "Alias applicability is not contained by its source availability.");
            }
        }

        FirmwareMapFactBinding<FirmwareCapabilityFact>[] bindings =
        [
            .. resolved.Values.Select(value => CreateBinding(
                value,
                applications[value.EffectiveKey],
                aliasApplicabilities)),
        ];
        ValidateCapabilityOverlap(bindings, structuresByMap);
        return bindings;
    }

    private static void ValidateCapabilityContainment(
        FirmwareFactApplicability applicability,
        FirmwareImageMap map,
        IReadOnlyDictionary<string, FirmwareMetadataStructure> structures,
        string path)
    {
        if (!FirmwareFactApplicabilityRelations.IsContainedBy(
                applicability, FirmwareFactApplicability.FromMap(map.Applicability), structures))
        {
            throw Error(path, "Capability applicability is not contained by its image map.");
        }
    }

    private static void ValidateCapabilityOverlap(
        IReadOnlyList<FirmwareMapFactBinding<FirmwareCapabilityFact>> bindings,
        Dictionary<string, IReadOnlyDictionary<string, FirmwareMetadataStructure>> structuresByMap)
    {
        foreach (IGrouping<(string MemberId, string MapId, string CapabilityId), FirmwareMapFactBinding<FirmwareCapabilityFact>> group in
                 bindings.GroupBy(static binding => (
                     binding.EffectiveKey.MemberId,
                     binding.EffectiveKey.MapId,
                     binding.Value.CapabilityId)))
        {
            FirmwareMapFactBinding<FirmwareCapabilityFact>[] candidates = [.. group];
            for (int index = 0; index < candidates.Length; index++)
            {
                for (int other = index + 1; other < candidates.Length; other++)
                {
                    if (FirmwareFactApplicabilityRelations.Overlaps(
                            candidates[index].Applicability,
                            candidates[other].Applicability,
                            structuresByMap[group.Key.MapId]))
                    {
                        throw Error(
                            "capabilities",
                            $"Capability '{group.Key.CapabilityId}' has overlapping evidence providers for " +
                            $"member '{group.Key.MemberId}' and map '{group.Key.MapId}'.");
                    }
                }
            }
        }
    }

    private static void ValidateSharedPredicateStructures(
        AliasDeclaration alias,
        FirmwareFactApplicability candidate,
        FirmwareFactApplicability container,
        Dictionary<string, IReadOnlyDictionary<string, FirmwareMetadataStructure>> structuresByMap)
    {
        IReadOnlyDictionary<string, FirmwareMetadataStructure> target = structuresByMap[alias.TargetKey.MapId];
        IReadOnlyDictionary<string, FirmwareMetadataStructure> source = structuresByMap[alias.SourceKey.MapId];
        foreach (string structureId in candidate.MetadataPredicates
                     .Concat(container.MetadataPredicates)
                     .Select(static predicate => predicate.MetadataStructureId)
                     .Distinct(StringComparer.Ordinal))
        {
            if (!target.TryGetValue(structureId, out FirmwareMetadataStructure? targetStructure) ||
                !source.TryGetValue(structureId, out FirmwareMetadataStructure? sourceStructure) ||
                !ReferenceEquals(targetStructure, sourceStructure))
            {
                throw Error(
                    $"{alias.Path}.applicability.metadataPredicates",
                    $"Source and target maps must select the same canonical metadata structure '{structureId}'.");
            }
        }
    }

    private static void ValidateAliasPredicateDependencies(
        IReadOnlyList<AliasDeclaration> aliases,
        Dictionary<FirmwareMapFactKey, FirmwareFactApplicability> aliasApplicabilities,
        IReadOnlyDictionary<string, MapInput> mapsById,
        IReadOnlyDictionary<FirmwareMapFactKey, ResolvedFact<FirmwareMetadataSet>> metadata)
    {
        var dependencies = aliases.ToDictionary(
            static alias => alias.TargetKey,
            static _ => new List<FirmwareMapFactKey>());
        foreach (AliasDeclaration alias in aliases)
        {
            if (dependencies.ContainsKey(alias.SourceKey))
            {
                dependencies[alias.TargetKey].Add(alias.SourceKey);
            }

            FirmwareFactApplicability applicability = aliasApplicabilities[alias.TargetKey];
            foreach (FirmwareMetadataPredicate predicate in applicability.MetadataPredicates)
            {
                FirmwareMapFactKey metadataKey = FindMetadataBindingForStructure(
                    alias.TargetKey.MemberId,
                    alias.TargetKey.MapId,
                    predicate.MetadataStructureId,
                    mapsById,
                    metadata);
                if (dependencies.ContainsKey(metadataKey))
                {
                    dependencies[alias.TargetKey].Add(metadataKey);
                }
            }
        }

        _ = AcyclicDependencyGraph.Sort(
            dependencies.Keys,
            key => dependencies[key].Distinct(),
            (_, dependency) => Error(
                "factAliases",
                $"Alias predicate dependency cycle includes '{DescribeKey(dependency)}'."));
    }

    private static FirmwareMapFactKey FindMetadataBindingForStructure(
        string memberId,
        string mapId,
        string structureId,
        IReadOnlyDictionary<string, MapInput> mapsById,
        IReadOnlyDictionary<FirmwareMapFactKey, ResolvedFact<FirmwareMetadataSet>> metadata)
    {
        // MaterializeStructuresByMap guarantees uniqueness and NormalizePredicate resolved this structure.
        return mapsById[mapId].Document.MetadataSetIds
            .Select(factId => new FirmwareMapFactKey(memberId, mapId, FirmwareFactKind.MetadataSet, factId))
            .First(key => metadata[key].Value.Structures.Any(structure =>
                StringComparer.Ordinal.Equals(structure.StructureId, structureId)));
    }

    private static void EnsureAllRegionSetsAreBound(
        IReadOnlyDictionary<string, FirmwareRegionSet> regionSetsById,
        IEnumerable<ResolvedFact<FirmwareRegionSet>> bindings)
    {
        var boundIds = new HashSet<string>(
            bindings.Select(static binding => binding.Value.CanonicalFactId),
            StringComparer.Ordinal);
        string? orphan = regionSetsById.Keys.FirstOrDefault(id => !boundIds.Contains(id));
        if (orphan is not null)
        {
            throw Error("regionSets", $"Region set '{orphan}' is not referenced by an image map.");
        }
    }

    private static MapInput FindMap(
        IReadOnlyDictionary<string, MapInput> mapsById,
        string mapId,
        string path)
    {
        return mapsById.TryGetValue(mapId, out MapInput? map)
            ? map
            : throw Error(path, $"Unknown image map '{mapId}'.");
    }

    private static void EnsureMapSelectsMember(MapInput map, string memberId, string path)
    {
        if (!map.Document.Applicability.MemberIds.Contains(memberId, StringComparer.Ordinal))
        {
            throw Error(path, $"Member '{memberId}' is not selected by image map '{map.Document.MapId}'.");
        }
    }

    private static void EnsureMapDeclaresFact(
        MapInput map,
        FirmwareFactKind kind,
        string factId,
        string path)
    {
        IReadOnlyList<string> declared = kind switch
        {
            FirmwareFactKind.RegionSet => map.Document.RegionSetIds,
            FirmwareFactKind.MetadataSet => map.Document.MetadataSetIds,
            FirmwareFactKind.Capability => throw new ArgumentOutOfRangeException(
                nameof(kind),
                "Capabilities are not declared by an image map fact list."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "Expected a physical fact kind."),
        };
        if (!declared.Contains(factId, StringComparer.Ordinal))
        {
            throw Error(
                path,
                $"Image map '{map.Document.MapId}' does not declare fact '{factId}'.");
        }
    }

    private static string FactCollectionName(FirmwareFactKind kind)
    {
        return kind switch
        {
            FirmwareFactKind.RegionSet => "regionSetIds",
            FirmwareFactKind.MetadataSet => "metadataSetIds",
            FirmwareFactKind.Capability => throw new ArgumentOutOfRangeException(
                nameof(kind),
                "Capabilities are not declared by an image map fact list."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "Expected a physical fact kind."),
        };
    }

    private static string DescribeKey(FirmwareMapFactKey key)
    {
        return $"{key.MemberId}/{key.MapId}/{key.FactKind}/{key.FactId}";
    }

}
