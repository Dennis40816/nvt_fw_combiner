// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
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
