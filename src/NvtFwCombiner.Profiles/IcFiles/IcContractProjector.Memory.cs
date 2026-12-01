// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<IcPhysicalMapCompilationContext> ProjectPhysicalContext(
        IcRuleSelection selection, IcCompilationIdentity identity, string mapId,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(identity);
        return Capture<IcPhysicalMapCompilationContext>(selection, () =>
        {
            if (identity.SourcePath != selection.Ic.SourcePath || identity.BindingId != selection.Binding.Id ||
                identity.RuleId != selection.Binding.RuleId || identity.LayoutId != selection.Layout.Id ||
                identity.PlanId != selection.Plan.Id || identity.NamingId != selection.Naming.Id ||
                !selection.Binding.IcRefs.Contains(identity.MemberId, StringComparer.Ordinal))
            {
                return Missing<IcPhysicalMapCompilationContext>(selection, "Context.IcIdentity", "exact selection identity is required");
            }
            IcFileResult<FirmwareMapGeometry?> memory = ProjectMemory(selection);
            if (memory is IcFileResult<FirmwareMapGeometry?>.Failure failure)
            {
                return new IcFileResult<IcPhysicalMapCompilationContext>.Failure(failure.Error);
            }
            if (((IcFileResult<FirmwareMapGeometry?>.Success)memory).Value is not { } geometry)
            {
                return Missing<IcPhysicalMapCompilationContext>(selection, "Context.Geometry", "a physical workflow is required");
            }
            if (selection.Ic.Topology is not { Kind: "numeric" } declaredTopology ||
                !selection.Facts.TryGetValue("ic-count", out IcFactValue? count) || count.Kind != YamlScalarKind.Integer)
            {
                return Missing<IcPhysicalMapCompilationContext>(selection, "Context.TopologyRequirement",
                    "a declared numeric topology and explicit ic-count fact are required");
            }
            long selectedCount = IcRuleSelector.ParseInteger(count);
            if (selectedCount < declaredTopology.MinimumCount || selectedCount > int.MaxValue || selectedCount <= 0 ||
                (declaredTopology.MaximumCount is { } maximum && selectedCount > maximum) ||
                (topologySelection is not null && topologySelection.ChipCount != selectedCount))
            {
                return Missing<IcPhysicalMapCompilationContext>(selection, "Context.Topology", "topology must equal the declared IC fact");
            }
            TopologySelection selectedTopology = topologySelection ?? new TopologySelection(checked((int)selectedCount),
                selectedCount.ToString(System.Globalization.CultureInfo.InvariantCulture), TopologySelectionSource.Requested, "ic-count");
            TopologyRequirement topologyRequirement = TopologyRequirement.RequireExactCount(checked((int)selectedCount));
            List<IcPhysicalBankContext> banks = [];
            foreach (IcBank bank in selection.Layout.Banks)
            {
                FirmwareRegion? region = geometry.Regions.FirstOrDefault(region => region.RegionId == bank.InstanceId);
                if (region is null || region.Range.Start != bank.Start)
                {
                    return Missing<IcPhysicalMapCompilationContext>(selection, "Context.Banks[" + bank.Id + "]",
                        "the bank requires its declared physical region instance");
                }
                banks.Add(new IcPhysicalBankContext(bank.Id, region.RegionId, region.Range));
            }
            return new IcFileResult<IcPhysicalMapCompilationContext>.Success(new IcPhysicalMapCompilationContext(
                identity, selection.Plan.Kind, mapId, geometry, banks, selectedTopology, sourceEnvelope,
                topologyRequirement: topologyRequirement));
        });
    }

    private static IcFileResult<FirmwareMapGeometry?> ProjectMemory(IcRuleSelection selection)
    {
        if (selection.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            return new IcFileResult<FirmwareMapGeometry?>.Success(null);
        }
        if (!selection.Layout.Banks.IsEmpty && selection.Layout.PhysicalRegions.IsEmpty)
        {
            return Missing<FirmwareMapGeometry?>(selection, "MemoryGeometry.Regions", "bank facets require the bank projection owner");
        }
        if (selection.Layout.PhysicalRegions.IsEmpty && !selection.Layout.RegionIssues.IsEmpty)
        {
            return new IcFileResult<FirmwareMapGeometry?>.Failure(selection.Layout.RegionIssues[0]);
        }
        if (selection.Layout.Size.Length is not { } capacity)
        {
            return Missing<FirmwareMapGeometry?>(selection, "MemoryGeometry.CapacityBytes", "physical layout size");
        }

        IcRegion[] physical = selection.Layout.PhysicalRegions.IsEmpty
            ? [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")]
            : [.. selection.Layout.PhysicalRegions];
        string[] spaces = [.. physical.Select(static region => region.Space).Distinct(StringComparer.Ordinal)];
        return spaces is [string space]
            ? new IcFileResult<FirmwareMapGeometry?>.Success(new FirmwareMapGeometry(space, capacity,
                physical.Select(region => ProjectRegion(region, selection.Plan.Mark))))
            : Missing<FirmwareMapGeometry?>(selection, "MemoryGeometry.AddressSpaceId", "one physical address space is required");
    }

    internal static FirmwareRegion ProjectRegion(IcRegion region, SourceMark mark)
    {
        FirmwareRegionOwner owner = region.Owner switch
        {
            "system" => FirmwareRegionOwner.System,
            "dp" => FirmwareRegionOwner.Dp,
            "tp" => FirmwareRegionOwner.Tp,
            "ldc" => FirmwareRegionOwner.Ldc,
            "register" => FirmwareRegionOwner.Register,
            "customer" => FirmwareRegionOwner.Customer,
            "shared" => FirmwareRegionOwner.Shared,
            "reserved" => FirmwareRegionOwner.Reserved,
            "unknown" => FirmwareRegionOwner.Unknown,
            _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, mark, region.Id)),
        };
        FirmwareRegionKind kind = region.Kind switch
        {
            "image" => FirmwareRegionKind.Image,
            "code" => FirmwareRegionKind.Code,
            "header" => FirmwareRegionKind.Header,
            "data" => FirmwareRegionKind.Data,
            "command" => FirmwareRegionKind.Command,
            "firmware-config" => FirmwareRegionKind.FirmwareConfig,
            "ctrlram" => FirmwareRegionKind.CtrlRam,
            "customer-information" => FirmwareRegionKind.CustomerInformation,
            "checksum" => FirmwareRegionKind.Checksum,
            "padding" => FirmwareRegionKind.Padding,
            "reserved" => FirmwareRegionKind.Reserved,
            "unmapped" => FirmwareRegionKind.Unmapped,
            _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, mark, region.Id)),
        };
        FirmwareWriteConstraint constraint = region.WriteConstraint is { } declared
            ? DeclaredWriteConstraint(declared, region, mark) : region.Access switch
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
