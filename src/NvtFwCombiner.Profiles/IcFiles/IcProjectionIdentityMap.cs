// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

// Projects admitted identities in published contracts and operation traces.
// Address spaces, execution order, bytes and processor authority are never translated.
internal sealed class IcProjectionIdentityMap(ImmutableDictionary<string, string> aliases)
{
    // Synchronous projection scratch; each caller owns an unshared instance.
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    internal ImmutableArray<string> Used => [.. _used.Order(StringComparer.Ordinal)];

    internal string Identity(string id)
    {
        if (!aliases.TryGetValue(id, out string? previous))
        {
            return id;
        }
        _ = _used.Add(id);
        return previous;
    }

    internal IcContractProjection Translate(IcContractProjection projection)
    {
        return projection with
        {
            InputContract = Map(projection.InputContract, Input),
            RegionAccessContract = Map(projection.RegionAccessContract, Access),
            MemoryGeometry = Map(projection.MemoryGeometry, Memory),
        };
    }

    internal CompositionPlan TranslateRelocationTrace(CompositionPlan plan)
    {
        return new CompositionPlan(plan.Initializations, plan.OutputSpaceId, plan.AddressSpaces,
            plan.OrderedOperations.Select(operation => operation.Kind == CompositionOperationKind.TransformScalar
                ? CompositionOperation.TransformScalar(Identity(operation.OperationId), operation.Sequence,
                    operation.SourceSpaceId!, operation.SourceRange!.Value, operation.TargetSpaceId, operation.TargetRange,
                    operation.ScalarTransform!, operation.OverlapPolicy, operation.Reason, operation.Provenance)
                : operation));
    }

    internal IcReadView ReadView(IcReadView view)
    {
        return view with
        {
            Id = Identity(view.Id),
            MetadataBindings = [.. view.MetadataBindings.Select(binding => binding with
            {
                Id = Identity(binding.Id),
                Targets = [.. binding.Targets.Select(target => new FirmwareMetadataReferenceTarget(target.Kind, Identity(target.TargetId)))
                    .OrderBy(static target => target.Kind).ThenBy(static target => target.TargetId, StringComparer.Ordinal)],
            }).OrderBy(static binding => binding.Id, StringComparer.Ordinal)],
        };
    }

    internal CompiledResolvedPhysicalView View(CompiledResolvedPhysicalView view)
    {
        return new CompiledResolvedPhysicalView(Identity(view.ViewId), view.AddressSpaceId,
            view.Range, view.GoverningRegionChain.Select(Region));
    }

    private CompiledInputContract Input(CompiledInputContract input)
    {
        return new CompiledInputContract(input.Slots, input.SpaceBindings.Select(binding =>
            new CompiledInputSpaceBinding(Identity(binding.AddressSpaceId), binding.SlotId, binding.InstancePolicy)), input.SelectionGroups);
    }

    private CompiledRegionAccessContract Access(CompiledRegionAccessContract access)
    {
        return new CompiledRegionAccessContract(access.Requirements.Select(requirement => new CompiledRegionAccessRequirement(
            Identity(requirement.RegionId), requirement.Access, requirement.Reason,
            requirement.AllowedSubregionIds.Select(Identity), requirement.GoverningRegionChain.Select(Region))),
            access.ResolvedViews.Select(View));
    }

    private FirmwareMapGeometry? Memory(FirmwareMapGeometry? memory)
    {
        return memory is null ? null : new FirmwareMapGeometry(memory.AddressSpaceId, memory.CapacityBytes, memory.Regions.Select(Region));
    }

    private FirmwareRegion Region(FirmwareRegion region)
    {
        return new FirmwareRegion(Identity(region.RegionId), region.ParentRegionId is { } parent ? Identity(parent) : null,
            region.Owner, region.Kind, region.Range, region.WriteConstraint, region.Alignment);
    }

    private static IcFileResult<T> Map<T>(IcFileResult<T> result, Func<T, T> translate)
    {
        return result is IcFileResult<T>.Success success ? new IcFileResult<T>.Success(translate(success.Value)) : result;
    }
}
