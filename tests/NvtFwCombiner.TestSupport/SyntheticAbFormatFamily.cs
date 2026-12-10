// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.TestSupport;

/// <summary>
/// Test-only configurable AB format. It reuses the family's Common maps, as the retired Desay variants did,
/// so tests keep exercising configuration, alias and staleness behavior without a production format.
/// </summary>
public static class SyntheticAbFormatFamily
{
    /// <summary>Synthetic format identity; never declared by a built-in profile.</summary>
    public const string FormatId = "format-a";

    /// <summary>Built-in display name of the synthetic format.</summary>
    public const string DisplayName = "Vendor layout";

    /// <summary>First default recognition byte.</summary>
    public const byte PrimaryRaw = 0x10;

    /// <summary>Second default recognition byte.</summary>
    public const byte SecondaryRaw = 0x11;

    /// <summary>The synthetic format declaration that <see cref="AddConfigurableFormat"/> adds.</summary>
    public static FirmwareAbFormatDefinition Definition { get; } = new(FormatId, DisplayName, [PrimaryRaw, SecondaryRaw]);

    private static readonly ConditionalWeakTable<FirmwareFamilyResolutionDefinition, FirmwareFamilyResolutionDefinition> Extended = [];

    /// <summary>Adds the synthetic format to a family that declares an AB format policy; other families pass through.</summary>
    public static FirmwareFamilyResolutionDefinition AddConfigurableFormat(FirmwareFamilyResolutionDefinition family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return family.AbFormatPolicy is null ? family : Extended.GetValue(family, static original =>
        {
            FirmwareAbFormatPolicy policy = original.AbFormatPolicy!;
            var extended = new FirmwareAbFormatPolicy(policy.ScopeId, policy.CommonFormatId, policy.CommonDisplayName,
                [.. policy.Formats, Definition],
                policy.PrimaryBindings,
                [.. policy.Variants, .. policy.Variants
                    .Where(variant => variant.FormatId == policy.CommonFormatId)
                    .Select(static variant => new FirmwareAbFormatVariant(variant.MemberId, FormatId, variant.MapId))]);
            // The content hash stays the source identity on purpose, although the policy differs.
            // AbMergeFormatAdmission requires the compiled primary's family hash to equal it, and
            // AbMergeFormatRunSummary checks the compiled map against it. This is safe only while no
            // production cache keys a family or policy by this hash; such a cache would mix both policies.
            return new FirmwareFamilyResolutionDefinition(original.FamilyId, original.FamilyVersion, original.FamilyContentHash,
                original.ImageMaps, original.MetadataSets, original.CapabilityBindings, original.FamilyRelationships,
                extended, original.FullImageMetadataViews);
        });
    }
}
