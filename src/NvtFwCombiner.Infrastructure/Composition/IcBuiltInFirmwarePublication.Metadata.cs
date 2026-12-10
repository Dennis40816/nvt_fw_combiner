// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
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

    /// <summary>Resolves the exact declared metadata provider definition.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveOwnedMetadataDefinition(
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
                // A bank-only companion supplies context, never another full-image discovery route.
                if (!_catalog.Ics.Values.Any(ic => ic.Layouts.ContainsKey(view.ImageMap.MapId)) &&
                    _catalog.PublishedRoutes.Any(route => route.DynamicPublication is { CompositeProfileId: not null } bank &&
                        bank.MemoryLayoutRoutes.Any(counterpart => counterpart.MapId == view.ImageMap.MapId)))
                {
                    continue;
                }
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

    /// <summary>Projects one diagnostic metadata definition from the declared field.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ReadMetadataDefinition(
        BuiltInIcMetadataFieldRequest request)
    {
        BuiltInFirmwareSourceResult<IcMetadataProjection> projected = ReadMetadataField(request);
        if (projected is BuiltInFirmwareSourceResult<IcMetadataProjection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused(refused.Refusal);
        }

        FirmwareMetadataStructureDefinition[] definitions = [.. projected.Require().Structures
            .Select(static structure => structure.Definition).Distinct()];
        return definitions.Length == 1
            ? new BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Available(definitions[0])
            : Missing<FirmwareMetadataStructureDefinition>($"Metadata.Field[{request.FieldId}].SingleDefinition");
    }

    /// <summary>Projects one diagnostic format policy from the declared field.</summary>
    internal BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy> ReadFormatPolicy(BuiltInIcMetadataFieldRequest request)
    {
        BuiltInFirmwareSourceResult<IcMetadataProjection> projected = ReadMetadataField(request);
        if (projected is BuiltInFirmwareSourceResult<IcMetadataProjection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy>.Refused(refused.Refusal);
        }

        ImmutableArray<FirmwareAbFormatPolicy> policies = projected.Require().FormatPolicies;
        return policies.Length == 1
            ? new BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy>.Available(policies[0])
            : Missing<FirmwareAbFormatPolicy>($"Metadata.Field[{request.FieldId}].SingleFormatPolicy");
    }

    private BuiltInFirmwareSourceResult<IcMetadataProjection> ReadMetadataField(BuiltInIcMetadataFieldRequest request)
    {
        if (!_catalog.Ics.TryGetValue(request.SourcePath, out IcFacts? ic))
        {
            return Missing<IcMetadataProjection>($"Metadata.Source[{request.SourcePath}]");
        }
        if (!ic.Layouts.TryGetValue(request.LayoutId, out IcLayout? layout))
        {
            return Missing<IcMetadataProjection>($"Metadata.Layout[{request.LayoutId}]");
        }

        IcLocatedField? field = layout.Fields.FirstOrDefault(field => field.Id == request.FieldId);
        if (field is null || (layout.MetadataMembership is { } membership && !membership.Contains(field.Id, StringComparer.Ordinal)))
        {
            return Missing<IcMetadataProjection>($"Metadata.Field[{request.FieldId}].Membership");
        }

        IcFileResult<IcMetadataProjection> result = IcMetadataProjector.ProjectField(layout, field);
        return result switch
        {
            IcFileResult<IcMetadataProjection>.Success success =>
                new BuiltInFirmwareSourceResult<IcMetadataProjection>.Available(success.Value),
            IcFileResult<IcMetadataProjection>.Failure failure =>
                new BuiltInFirmwareSourceResult<IcMetadataProjection>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
                    $"Metadata.Field[{request.FieldId}].{failure.Error.Subject}", failure.Error)),
            _ => throw new InvalidOperationException("Unknown IC metadata projection result."),
        };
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
