// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
        FirmwareMetadataStructureDefinitionReferenceDocument reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        // Neither a matching DefinitionId nor a view's source family declares
        // that family's ownership of a definition. Never search V2 to supply it.
        return RefuseMetadata<FirmwareMetadataStructureDefinition>("Metadata.ExactProviderDefinition",
            [new BuiltInFirmwareMetadataItemRefusal(
                $"{reference.FamilyId}@{reference.FamilyVersion}/{reference.FamilyContentHash}/{reference.StructureId}",
                ["Metadata.ProviderDefinitionOwnership"])]);
    }

    public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(dynamicDefinitions);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused(refused.Refusal);
        }

        return RefuseMetadata<CanonicalCapabilityDisclosure>("Disclosure.CompleteInventory",
            [.. _catalog.Value.Require().Ics.Values.SelectMany(static ic => ic.IcIds)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
                .Select(static icId => new BuiltInFirmwareMetadataItemRefusal(icId,
                    ["Disclosure.ProfileSummaryIdentityAndAdmission", "Disclosure.FamilyRelationshipsAndEvidence",
                        "Disclosure.NumberChoicesAndDpPerspective"]))]);
    }

    public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Refused(refused.Refusal);
        }

        // The declaration retains targets, empty bindings and source hashes.
        // It does not own the canonical family/map/metadata-set envelope, or a
        // trusted bundle identity required by today's MetadataPlanDefinition.
        return RefuseMetadata<IReadOnlyList<MetadataPlanDefinition>>("FullImageMetadata.CompletePlans",
            [.. _catalog.Value.Require().Ics.Values.SelectMany(static ic => ic.MetadataViews)
                .OrderBy(static view => view.Source.FamilyId, StringComparer.Ordinal)
                .ThenBy(static view => view.Id, StringComparer.Ordinal)
                .SelectMany(static view => view.Members.Order(StringComparer.Ordinal).Select(member =>
                    new BuiltInFirmwareMetadataItemRefusal($"{view.Source.FamilyId}/{view.Id}/{member}",
                        ["FullImageMetadata.CanonicalFamilyMapAndMetadataSetBindings",
                            "FullImageMetadata.TrustedSourceIdentity"])))]);
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        return Missing<FirmwareFamilyResolutionDefinition>("Configuration.FamilyIdentityAndMetadataEnvelope");
    }

    // These independent read-only values are diagnostic products. They grant
    // no provider ownership, complete layout, integrity or route admission.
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
        ArgumentNullException.ThrowIfNull(request);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcMetadataProjection>.Refused(refused.Refusal);
        }

        if (!_catalog.Value.Require().Ics.TryGetValue(request.SourcePath, out IcFacts? ic))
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

    private BuiltInFirmwareSourceResult<T> RefuseMetadata<T>(string fact,
        ImmutableArray<BuiltInFirmwareMetadataItemRefusal> items)
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<T>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<T>.Refused(new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact)
            {
                MetadataItems = items,
            });
    }
}
