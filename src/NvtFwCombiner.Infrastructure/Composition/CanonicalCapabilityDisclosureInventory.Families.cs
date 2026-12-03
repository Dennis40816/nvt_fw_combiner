// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class CanonicalCapabilityDisclosureInventory
{
    internal static CapabilityFamilySummary CreateFamilySummary(
        string icId, IReadOnlyList<FirmwareFamilyResolutionDefinition> families)
    {
        ArgumentNullException.ThrowIfNull(families);
        return CreateFamilySummary(icId, families.SelectMany(family => family.FamilyRelationships
            .Where(relationship => relationship.MemberIds.Contains(icId, StringComparer.Ordinal))
            .Select(relationship => new FamilyBinding(family.FamilyId, family.FamilyVersion,
                family.FamilyContentHash, relationship))));
    }

    private static CapabilityFamilySummary CreateFamilySummary(string icId, IEnumerable<FamilyBinding> discovered)
    {
        Dictionary<(string FamilyId, string RelationshipId), FamilyBinding> unique = [];
        foreach (FamilyBinding binding in discovered)
        {
            (string FamilyId, string RelationshipId) key = (binding.FamilyId, binding.Relationship.RelationshipId);
            if (unique.TryGetValue(key, out FamilyBinding? previous))
            {
                if (!SameBinding(previous, binding))
                {
                    throw new InvalidDataException($"Conflicting canonical family disclosure for '{icId}'.");
                }
            }
            else
            {
                unique.Add(key, binding);
            }
        }
        FamilyBinding[] bindings = [.. unique.Values];
        if (bindings.Count(static binding => binding.Relationship is PerfectFamilyRelationship) > 1)
        {
            throw new InvalidDataException($"Overlapping Perfect-family disclosure for '{icId}'.");
        }
        IEnumerable<FamilyBinding>
            selectedSource = bindings.Any(static binding =>
                binding.Relationship is PerfectFamilyRelationship)
                    ? bindings.Where(static binding =>
                        binding.Relationship is PerfectFamilyRelationship)
                    : bindings.Where(static binding =>
                        binding.Relationship is SharedFactRelationship);
        FamilyBinding[] selected =
            [.. selectedSource];
        string[] familyIds =
        [
            .. selected.Select(static binding => binding.FamilyId)
                .Distinct(StringComparer.Ordinal),
        ];
        return selected.Length == 0
            ? new CapabilityFamilySummary(
                null,
                CapabilityFamilyRelationship.Standalone,
                null)
            : familyIds.Length != 1
                ? throw new InvalidDataException(
                    $"Canonical family facts for '{icId}' resolve to multiple families: " +
                    string.Join(", ", familyIds.Order(StringComparer.Ordinal)))
                : new CapabilityFamilySummary(
                    familyIds[0],
                    selected[0].Relationship is PerfectFamilyRelationship
                        ? CapabilityFamilyRelationship.PerfectAlias
                        : CapabilityFamilyRelationship.PartialAlias,
                    string.Join(
                        " ",
                        selected.Select(static binding => binding.Relationship.Reason)
                            .Distinct(StringComparer.Ordinal)
                            .Order(StringComparer.Ordinal)));
    }

}
