// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Projects route metadata from the admitted exact plan binding.</summary>
    internal BuiltInFirmwareSourceResult<MetadataPlanDefinition> CreateStaticMetadata(
        CapabilityRouteIdentity identity, IcRuleSelection selection, IcPublishedProfile profile,
        IcPhysicalMapCompilationContext context, CompiledInputContract inputs, IcPublishedPlanBinding planBinding)
    {
        IcMetadataProjection projection = IcMetadataProjector.Project(selection.Layout);
        // ADR 0087 admits only plan equality. It does not rewrite the declared
        // integrity kind or suppress unrelated metadata projection failures.
        IcFileError? error = projection.Errors.FirstOrDefault(candidate =>
            !IsBoundIntegrityDiagnostic(candidate, selection, planBinding));
        if (error is not null)
        {
            return StaticProjectionFailure<MetadataPlanDefinition>(identity, error);
        }
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused(refused.Refusal);
        }
        if (profile.MetadataPlan.IsDefaultOrEmpty)
        {
            return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings");
        }
        MetadataPlanSourceIdentity metadataSource = MetadataPlanSourceIdentity.ForIcSource(
            profile.ProfileId, profile.ProfileVersion, context.IcIdentity ??
                throw new InvalidOperationException("IC metadata requires the producer's source identity.")) with
        {
            IncludeLdcVersionInName = Features.IsEnabled(identity.IcId, FeatureScope.Naming, "NfcLdcVersionNaming"),
        };
        List<MetadataPlanEntry> entries = [];
        foreach (IcPublishedMetadataBinding declaration in profile.MetadataPlan)
        {
            if (declaration.SpaceId is { } spaceId &&
                selection.Layout.Inputs.TryGetValue(spaceId, out IcInput? input) && !input.Required &&
                !inputs.SpaceBindings.Any(binding => binding.AddressSpaceId == spaceId))
            {
                continue;
            }
            BuiltInFirmwareSourceResult<MetadataPlanEntry> entry = CreateStaticMetadataEntry(
                identity, context, inputs, declaration, families.Require(), metadataSource);
            if (entry is BuiltInFirmwareSourceResult<MetadataPlanEntry>.Refused entryRefusal)
            {
                return new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused(entryRefusal.Refusal);
            }
            entries.Add(entry.Require());
        }
        return entries.Count == 0
            ? Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings")
            : new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Available(new(entries, metadataSource));
    }

    private static BuiltInFirmwareSourceResult<MetadataPlanEntry> CreateStaticMetadataEntry(
        CapabilityRouteIdentity identity, IcPhysicalMapCompilationContext context, CompiledInputContract inputs,
        IcPublishedMetadataBinding declaration, ImmutableArray<IcProjectedMetadataFamily> families,
        MetadataPlanSourceIdentity metadataSource)
    {
        string fact = $"Routes[{identity.RouteId}].MetadataPlan.Bindings[{declaration.Id}]";
        CompiledInputSpaceBinding[] bindings = [.. inputs.SpaceBindings.Where(candidate =>
            candidate.AddressSpaceId == declaration.SpaceId)];
        if (bindings is not [CompiledInputSpaceBinding binding] ||
            !inputs.Slots.Any(slot => slot.SlotId == binding.SlotId))
        {
            return Missing<MetadataPlanEntry>(fact + ".Targets");
        }
        if (declaration.StructureId is not { } structureId)
        {
            return Missing<MetadataPlanEntry>(fact + ".MetadataSet");
        }
        if (declaration.Purposes.IsDefaultOrEmpty)
        {
            return Missing<MetadataPlanEntry>(fact + ".Purposes");
        }
        if (declaration.Targets.IsDefaultOrEmpty)
        {
            return Missing<MetadataPlanEntry>(fact + ".Targets");
        }
        if (declaration.EvidenceRefs.IsDefault)
        {
            return Missing<MetadataPlanEntry>(fact + ".EvidenceRefs");
        }
        BuiltInFirmwareSourceResult<FirmwareImageMap> mapResult = ResolveStaticMetadataMap(identity, context, declaration, families);
        if (mapResult is BuiltInFirmwareSourceResult<FirmwareImageMap>.Refused mapRefusal)
        {
            return new BuiltInFirmwareSourceResult<MetadataPlanEntry>.Refused(mapRefusal.Refusal);
        }
        FirmwareImageMap map = mapResult.Require();
        FirmwareMapFactBinding<FirmwareMetadataSet>[] sets = [.. map.MetadataSetBindings.Where(candidate =>
            candidate.EffectiveKey.MemberId == identity.IcId && candidate.Value.Structures.Any(item =>
                item.StructureId == structureId && item.ArtifactBindingId == binding.AddressSpaceId))];
        if (sets is not [FirmwareMapFactBinding<FirmwareMetadataSet> set])
        {
            return Missing<MetadataPlanEntry>(fact + ".MetadataSet");
        }
        FirmwareMetadataStructure structure = set.Value.Structures.First(item => item.StructureId == structureId &&
            item.ArtifactBindingId == binding.AddressSpaceId);
        return new BuiltInFirmwareSourceResult<MetadataPlanEntry>.Available(MetadataPlanEntry.ForIcContext(
            declaration.Id, binding.AddressSpaceId, binding.SlotId, context, map, set, structure,
            declaration.Targets, declaration.Purposes.Select(StaticMetadataPurpose), declaration.EvidenceRefs, metadataSource));
    }

    private static BuiltInFirmwareSourceResult<FirmwareImageMap> ResolveStaticMetadataMap(
        CapabilityRouteIdentity identity, IcPhysicalMapCompilationContext context,
        IcPublishedMetadataBinding declaration, ImmutableArray<IcProjectedMetadataFamily> families)
    {
        if (declaration.Source is not { } source || declaration.MapId != context.MapId)
        {
            return Missing<FirmwareImageMap>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        FirmwareImageMap[] maps = [.. RouteDeclaredFamilies(families, source)
            .SelectMany(static owner => owner.Family.ImageMaps).Where(candidate => candidate.MapId == declaration.MapId &&
                candidate.Applicability.MemberIds.Contains(identity.IcId, StringComparer.Ordinal))];
        return maps is [FirmwareImageMap map]
            && context.MetadataMap is { } metadataMap && map.MapId == metadataMap.MapId
            ? new BuiltInFirmwareSourceResult<FirmwareImageMap>.Available(metadataMap)
            : Missing<FirmwareImageMap>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapBinding");
    }

    // A route reads the exact family its plan names, as V2 does with the profile-bound family. The provider role
    // governs definitions shared across families and full-image views, not a route's own family.
    private static IEnumerable<IcProjectedMetadataFamily> RouteDeclaredFamilies(
        ImmutableArray<IcProjectedMetadataFamily> families, IcMetadataViewSource source)
    {
        return families.Where(owner => owner.Family.FamilyId == source.FamilyId &&
            owner.Family.FamilyVersion == source.FamilyVersion &&
            owner.Declaration.SourceContentHash == source.ContentHash);
    }

    private static bool IsBoundIntegrityDiagnostic(IcFileError error, IcRuleSelection selection, IcPublishedPlanBinding binding)
    {
        return binding.Kind == IcPublishedPlanBindingKind.Exact && error.Code == IcFileErrorCode.MissingFact &&
            binding.Selection.SourcePath == selection.Ic.SourcePath &&
            binding.Selection.BindingId == selection.Binding.Id && binding.Selection.LayoutId == selection.Layout.Id &&
            binding.Selection.PlanId == selection.Plan.Id && selection.Layout.Integrity.Any(integrity =>
                integrity.Kind == "unknown" && error.Subject == "integrity." + integrity.Id);
    }

    private static MetadataReferencePurpose StaticMetadataPurpose(string purpose)
    {
        return purpose switch
        {
            "map-resolution" => MetadataReferencePurpose.MapResolution,
            "validation" => MetadataReferencePurpose.Validation,
            "output-naming" => MetadataReferencePurpose.OutputNaming,
            "display" => MetadataReferencePurpose.Display,
            "version" => MetadataReferencePurpose.Version,
            "inspection" => MetadataReferencePurpose.Inspection,
            "formatting" => MetadataReferencePurpose.Formatting,
            "copy" => MetadataReferencePurpose.Copy,
            "relocation" => MetadataReferencePurpose.Relocation,
            "integrity" => MetadataReferencePurpose.Integrity,
            "processor" => MetadataReferencePurpose.Processor,
            "memory-projection" => MetadataReferencePurpose.MemoryProjection,
            "report-classification" => MetadataReferencePurpose.ReportClassification,
            _ => throw new ArgumentException("Unknown IC metadata purpose.", nameof(purpose)),
        };
    }
}
