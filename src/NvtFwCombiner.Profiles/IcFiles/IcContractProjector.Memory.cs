// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    private sealed record IcPhysicalContextFacts(FirmwareMapGeometry Geometry, List<IcPhysicalBankContext> Banks,
        TopologyRequirement? TopologyRequirement, int DeclaredChipCount);

    internal static IcFileResult<IcPhysicalMapCompilationContext> ProjectPhysicalContext(
        IcRuleSelection selection, IcCompilationIdentity identity, string mapId,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(identity);
        return Capture<IcPhysicalMapCompilationContext>(selection, () =>
        {
            IcPhysicalContextFacts facts = IcDocument.Value(ProjectPhysicalContextFacts(selection, identity, topologySelection));
            return new IcFileResult<IcPhysicalMapCompilationContext>.Success(new IcPhysicalMapCompilationContext(
                identity, selection.Plan.Kind, mapId, facts.Geometry, facts.Banks, topologySelection, sourceEnvelope,
                topologyRequirement: facts.TopologyRequirement, declaredChipCount: facts.DeclaredChipCount));
        });
    }

    private static IcFileResult<IcPhysicalContextFacts> ProjectPhysicalContextFacts(
        IcRuleSelection selection, IcCompilationIdentity identity, TopologySelection? topologySelection = null)
    {
        return Capture<IcPhysicalContextFacts>(selection, () =>
        {
            if (identity.SourcePath != selection.Ic.SourcePath || identity.BindingId != selection.Binding.Id ||
                identity.RuleId != selection.Binding.RuleId || identity.LayoutId != selection.Layout.Id ||
                identity.PlanId != selection.Plan.Id || identity.NamingId != selection.Naming.Id ||
                !selection.Binding.IcRefs.Contains(identity.MemberId, StringComparer.Ordinal))
            {
                return Missing<IcPhysicalContextFacts>(selection, "Context.IcIdentity", "exact selection identity is required");
            }
            IcFileResult<FirmwareMapGeometry?> memory = ProjectMemory(selection);
            if (memory is IcFileResult<FirmwareMapGeometry?>.Failure failure)
            {
                return new IcFileResult<IcPhysicalContextFacts>.Failure(failure.Error);
            }
            IcProjectionIdentityMap identities = new(selection.Ic.IdentityAliases);
            if (identities.Memory(((IcFileResult<FirmwareMapGeometry?>.Success)memory).Value) is not { } geometry)
            {
                return Missing<IcPhysicalContextFacts>(selection, "Context.Geometry", "a physical workflow is required");
            }
            if (selection.Ic.Topology is not { Kind: "numeric" } declaredTopology ||
                !selection.Facts.TryGetValue("ic-count", out IcFactValue? count) || count.Kind != YamlScalarKind.Integer)
            {
                return Missing<IcPhysicalContextFacts>(selection, "Context.TopologyRequirement",
                    "a declared numeric topology and explicit ic-count fact are required");
            }
            long selectedCount = IcRuleSelector.ParseInteger(count);
            if (selectedCount < declaredTopology.MinimumCount || selectedCount > int.MaxValue || selectedCount <= 0 ||
                (declaredTopology.MaximumCount is { } maximum && selectedCount > maximum) ||
                (topologySelection is not null && topologySelection.ChipCount != selectedCount))
            {
                return Missing<IcPhysicalContextFacts>(selection, "Context.Topology", "topology must equal the declared IC fact");
            }
            TopologyRequirement? topologyRequirement = topologySelection is null
                ? null : TopologyRequirement.RequireExactCount(checked((int)selectedCount));
            List<IcPhysicalBankContext> banks = [];
            foreach (IcBank bank in selection.Layout.Banks)
            {
                FirmwareRegion? region = geometry.Regions.FirstOrDefault(region => region.RegionId == bank.Id);
                if (region is null || region.Range.Start != bank.Start)
                {
                    return Missing<IcPhysicalContextFacts>(selection, "Context.Banks[" + bank.Id + "]",
                        "the bank requires its declared physical region instance");
                }
                banks.Add(new IcPhysicalBankContext(bank.Id, region.RegionId, region.Range));
            }
            return new IcFileResult<IcPhysicalContextFacts>.Success(new(geometry, banks, topologyRequirement, checked((int)selectedCount)));
        }, failureSubject: nameof(IcPhysicalMapCompilationContext));
    }

    internal static IcFileResult<FirmwareMapGeometry?> ProjectMemory(IcRuleSelection selection)
    {
        if (selection.Plan.Traits.IsLogical)
        {
            return new IcFileResult<FirmwareMapGeometry?>.Success(null);
        }
        if (selection.Layout.PhysicalRegions.IsEmpty && !selection.Layout.RegionIssues.IsEmpty)
        {
            return new IcFileResult<FirmwareMapGeometry?>.Failure(selection.Layout.RegionIssues[0]);
        }
        if (selection.Layout.Size.Length is not { } capacity)
        {
            return Missing<FirmwareMapGeometry?>(selection, "MemoryGeometry.CapacityBytes", "physical layout size");
        }

        FirmwareMapGeometry? geometry = selection.Layout.Geometry is { } bound && bound.CapacityBytes == capacity
            ? bound : CreateGeometry(selection.Layout, capacity, selection.Plan.Mark);
        return geometry is null
            ? Missing<FirmwareMapGeometry?>(selection, "MemoryGeometry.AddressSpaceId", "one physical address space is required")
            : new IcFileResult<FirmwareMapGeometry?>.Success(geometry);
    }

    internal static FirmwareMapGeometry? CreateGeometry(IcLayout layout, long capacity, SourceMark mark)
    {
        IEnumerable<IcRegion> regions = layout.PhysicalRegions.IsEmpty
            ? layout.Regions.Values.Where(static region => region.Origin == "map")
            : layout.PhysicalRegions;
        string[] spaces = [.. regions.Select(static region => region.Space).Distinct(StringComparer.Ordinal)];
        return spaces is [string space]
            ? new FirmwareMapGeometry(space, capacity, regions.Select(region => ProjectRegion(region, mark)))
            : null;
    }

    internal static FirmwareRegion ProjectRegion(IcRegion region, SourceMark mark)
    {
        FirmwareRegionOwner owner = FirmwareRegion.ParseOwner(region.Owner)
            ?? throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, mark, region.Id));
        FirmwareRegionKind kind = FirmwareRegion.ParseKind(region.Kind)
            ?? throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, mark, region.Id));
        FirmwareWriteConstraint constraint = region.WriteConstraint is { } declared
            ? FirmwareRegion.ParseWriteConstraint(declared) is { } value && value != FirmwareWriteConstraint.DeclaredSubregions
                ? value
                : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, "write-constraint", region.Id))
            : region.Access switch
            {
                "explicit" => FirmwareWriteConstraint.ExplicitRange,
                "whole" => FirmwareWriteConstraint.WholeRegion,
                "hidden" or "read-only" => FirmwareWriteConstraint.Forbidden,
                _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, mark, region.Id)),
            };
        return new FirmwareRegion(region.Id, region.Parent, owner, kind, region.Range, constraint,
            checked((int)(region.Alignment ?? 1)));
    }
}
