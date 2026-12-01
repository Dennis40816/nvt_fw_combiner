// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext> CreateStaticContext(
        CapabilityRouteIdentity identity, IcPublishedProfile profile, IcRuleSelection selection,
        IcCompilationIdentity compilationIdentity)
    {
        if (profile.MetadataPlan.IsDefaultOrEmpty || profile.MetadataPlan[0].Source is not { } source)
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused(refused.Refusal);
        }
        IcProjectedMetadataFamily[] owners = [.. families.Require().Where(candidate => candidate.Declaration.MetadataProvider &&
            candidate.Family.FamilyId == source.FamilyId && candidate.Family.FamilyVersion == source.FamilyVersion &&
            candidate.Declaration.SourceContentHash == source.ContentHash)];
        if (owners is not [IcProjectedMetadataFamily owner] || profile.MetadataPlan.Any(binding =>
            binding.Source != source || binding.MapId != identity.MapVariant))
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        FirmwareMapResolutionResult resolved = owner.Family.ResolveMapWithinForProfile(new FirmwareMapResolutionInputs(
            identity.IcId, identity.WorkflowId, selection.Layout.Size.Length ?? 0, null, []),
            new HashSet<string>(StringComparer.Ordinal) { identity.MapVariant }, new HashSet<string>(StringComparer.Ordinal));
        if (resolved.ResolvedMap is not { } facts)
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].Context.StaticMapResolution");
        }
        IcFileResult<IcPhysicalMapCompilationContext> projected = IcContractProjector.ProjectStaticPhysicalContext(
            selection, compilationIdentity, facts);
        return projected is IcFileResult<IcPhysicalMapCompilationContext>.Success success
            ? new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Available(success.Value)
            : StaticProjectionFailure<IcPhysicalMapCompilationContext>(identity,
                ((IcFileResult<IcPhysicalMapCompilationContext>.Failure)projected).Error);
    }
}
