// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ReadMetadataFamilies()
    {
        return _metadataFamilies.Value;
    }

    private BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ProjectMetadataFamilies()
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused(refused.Refusal);
        }
        IcRuleCatalog catalog = _catalog.Value.Require();
        if (!catalog.Ics.Values.Any(static ic => !ic.MetadataFamilies.IsEmpty))
        {
            return Missing<ImmutableArray<IcProjectedMetadataFamily>>("Metadata.FamilyEnvelopeDeclarations");
        }
        string receiptHash = MetadataTreeHash();
        return IcMetadataEnvelopeProjector.Project(catalog, receiptHash) switch
        {
            IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success success =>
                new BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Available(success.Value),
            IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure failure =>
                new BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
                    failure.Error.Subject ?? "Metadata.FamilyEnvelope", failure.Error)),
            _ => throw new InvalidOperationException("Unknown metadata envelope projection result."),
        };
    }

    private string MetadataTreeHash()
    {
        return _capture.Value.Capture!.Identity.TreeDigest;
    }

    private string MetadataReceiptHash()
    {
        return _capture.Value.Capture!.ReceiptSha256;
    }

    private BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveOwnedMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused(refused.Refusal);
        }
        FirmwareMetadataStructureDefinition[] matches = [.. projected.Require()
            .Where(item => item.Declaration.MetadataProvider && item.Family.FamilyId == reference.FamilyId &&
                item.Family.FamilyVersion == reference.FamilyVersion && item.Family.FamilyContentHash == reference.FamilyContentHash)
            .SelectMany(static item => item.Family.MetadataSets).SelectMany(static set => set.Structures)
            .Where(structure => structure.Definition.DefinitionId == reference.StructureId)
            .Select(static structure => structure.Definition)];
        return matches.Length > 0 && matches.All(candidate => ReferenceEquals(candidate, matches[0]))
            ? new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available(matches[0])
            : RefuseMetadata<FirmwareMetadataStructureDefinition>("Metadata.ExactProviderDefinition",
                [new BuiltInFirmwareMetadataItemRefusal(
                    $"{reference.FamilyId}@{reference.FamilyVersion}/{reference.FamilyContentHash}/{reference.StructureId}",
                    ["Metadata.ProviderDefinitionOwnership"])]);
    }

    private BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadOwnedConfigurationFamily()
    {
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused(refused.Refusal);
        }
        IcProjectedMetadataFamily[] owners = [.. projected.Require().Where(static item => item.Declaration.ConfigurationProvider)];
        return owners.Length == 1
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Available(owners[0].Family)
            : Missing<FirmwareFamilyResolutionDefinition>("Configuration.ExactProviderDeclaration");
    }

    private BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateOwnedFullImageMetadataPlans()
    {
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Refused(refused.Refusal);
        }
        List<MetadataPlanDefinition> plans = [];
        foreach (IcProjectedMetadataFamily owner in projected.Require().Where(static item => item.Declaration.MetadataProvider))
        {
            foreach (FirmwareFullImageMetadataView view in owner.Family.FullImageMetadataViews ?? [])
            {
                foreach (string member in view.MemberIds)
                {
                    CanonicalFullImageMetadataContext context = new(owner.Family, view, member, MetadataReceiptHash());
                    List<MetadataPlanEntry> entries = [];
                    foreach (FirmwareFullImageMetadataBinding binding in view.MetadataBindings)
                    {
                        FirmwareMapFactBinding<FirmwareMetadataSet>[] sets = [.. view.ImageMap.MetadataSetBindings.Where(candidate =>
                            candidate.EffectiveKey.MemberId == member &&
                            candidate.Value.Structures.Any(structure => ReferenceEquals(structure, binding.Structure)))];
                        if (sets.Length != 1)
                        {
                            return Missing<IReadOnlyList<MetadataPlanDefinition>>(
                                $"FullImageMetadata[{owner.Family.FamilyId}/{view.ViewId}/{member}/{binding.BindingId}].MetadataSetBinding");
                        }
                        entries.Add(new MetadataPlanEntry(context, binding, sets[0]));
                    }
                    plans.Add(new MetadataPlanDefinition(context, entries));
                }
            }
        }
        return new BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Available(
            [.. plans.OrderBy(static plan => plan.FullImageContext!.Family.FamilyId, StringComparer.Ordinal)
                .ThenBy(static plan => plan.FullImageContext!.View.ViewId, StringComparer.Ordinal)
                .ThenBy(static plan => plan.FullImageContext!.MemberId, StringComparer.Ordinal)]);
    }
}
