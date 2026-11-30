// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<MetadataPlanDefinition> CreateStaticMetadata(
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
        IcReadView[] views = [.. selection.Ic.ReadViews.Values.Where(candidate =>
            candidate.MapId == context.MapId && candidate.Members.Contains(identity.IcId, StringComparer.Ordinal))];
        if (views is not [IcReadView view] || view.Source is not { } source)
        {
            return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        FirmwareImageMap[] maps = [.. families.Require().Where(owner => owner.Declaration.MetadataProvider &&
            owner.Family.FamilyId == source.FamilyId && owner.Family.FamilyVersion == source.FamilyVersion &&
            owner.Declaration.SourceContentHash == source.ContentHash)
            .SelectMany(static owner => owner.Family.ImageMaps).Where(candidate => candidate.MapId == context.MapId &&
                candidate.Applicability.MemberIds.Contains(identity.IcId, StringComparer.Ordinal))];
        if (maps is not [FirmwareImageMap map])
        {
            return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapBinding");
        }
        MetadataPlanSourceIdentity metadataSource = MetadataPlanSourceIdentity.ForIcSource(
            profile.ProfileId, profile.ProfileVersion, context.IcIdentity ??
                throw new InvalidOperationException("IC metadata requires the producer's source identity."));
        List<MetadataPlanEntry> entries = [];
        HashSet<string> active = [.. inputs.Slots.Select(static slot => slot.SlotId)];
        foreach (IcMetadataBindingProjection binding in projection.Bindings.Where(binding => active.Contains(binding.Input)))
        {
            if (binding.Targets.IsEmpty || binding.RelocationGroup is not null || !binding.Transforms.IsEmpty)
            {
                return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings[{binding.Id}].Targets");
            }
            FirmwareMapFactBinding<FirmwareMetadataSet>[] sets = [.. map.MetadataSetBindings.Where(candidate =>
                candidate.EffectiveKey.MemberId == identity.IcId &&
                candidate.Value.Structures.Any(item => item.StructureId == binding.StructureId &&
                    item.ArtifactBindingId == binding.Input))];
            if (sets is not [FirmwareMapFactBinding<FirmwareMetadataSet> set])
            {
                return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings[{binding.Id}].MetadataSet");
            }
            FirmwareMetadataStructure structure = set.Value.Structures.First(item => item.StructureId == binding.StructureId &&
                item.ArtifactBindingId == binding.Input);
            // A full-image inspection binding supplies evidence only for its
            // exact declared targets. It cannot stand in for a profile binding.
            IcReadMetadataBinding[] declarations = [.. view.MetadataBindings.Where(candidate => candidate.Id == binding.Id &&
                candidate.StructureId == binding.StructureId && candidate.Targets.SequenceEqual(binding.Targets))];
            if (declarations is not [IcReadMetadataBinding declared])
            {
                return Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings[{binding.Id}].EvidenceRefs");
            }
            entries.Add(MetadataPlanEntry.ForIcContext(binding.Id, binding.Input, binding.Input, context, map, set,
                structure, binding.Targets, binding.Uses.Select(StaticMetadataPurpose), declared.EvidenceRefs, metadataSource));
        }
        return entries.Count == 0
            ? Missing<MetadataPlanDefinition>($"Routes[{identity.RouteId}].MetadataPlan.Bindings")
            : new BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Available(new(entries, metadataSource));
    }

    private static bool IsBoundIntegrityDiagnostic(IcFileError error, IcRuleSelection selection, IcPublishedPlanBinding binding)
    {
        return error.Code == IcFileErrorCode.MissingFact && binding.Selection.SourcePath == selection.Ic.SourcePath &&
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
