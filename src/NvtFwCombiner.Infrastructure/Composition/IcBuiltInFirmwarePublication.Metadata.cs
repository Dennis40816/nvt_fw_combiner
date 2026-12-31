// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Reads the one normalized metadata snapshot for the capture.</summary>
    internal BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ReadMetadataFamilies()
    {
        return _metadataFamilies.Value;
    }

    private BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> ProjectMetadataFamilies()
    {
        IcRuleCatalog catalog = _catalog;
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
        return _capture.Identity.TreeDigest;
    }

    private string MetadataReceiptHash()
    {
        return _capture.ReceiptSha256;
    }

    /// <summary>Reads the uniquely declared configuration provider.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadOwnedConfigurationFamily()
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

    /// <summary>Projects full-image metadata plans in canonical publication order.</summary>
    internal BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateOwnedFullImageMetadataPlans()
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

    /// <summary>Creates a missing metadata refusal with its item diagnostics.</summary>
    internal static BuiltInFirmwareSourceResult<T>.Refused RefuseMetadata<T>(string fact,
        ImmutableArray<BuiltInFirmwareMetadataItemRefusal> items)
    {
        return new(new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact)
        {
            MetadataItems = items,
        });
    }
}
