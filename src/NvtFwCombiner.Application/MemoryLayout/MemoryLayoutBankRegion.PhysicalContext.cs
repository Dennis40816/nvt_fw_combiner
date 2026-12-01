// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

public sealed partial class MemoryLayoutBankRegion
{
    internal MemoryLayoutBankRegion(MemoryLayoutBankLocator bank,
        IPhysicalCompilationContext local, FirmwareRegion localRegion)
    {
        Bank = bank;
        LocalPhysicalContext = local;
        if (local is MapBoundV2CompilationContext legacy)
        {
            LocalMap = legacy.ResolvedMap;
        }
        LocalRegion = localRegion;
        Range = ValidatePlacement(bank, local.Geometry, localRegion);
    }

    /// <summary>Original physical context when the caller supplied one.</summary>
    internal IPhysicalCompilationContext? LocalPhysicalContext { get; }
    /// <summary>Original checked geometry, independent of family custody.</summary>
    public FirmwareMapGeometry LocalGeometry => LocalPhysicalContext?.Geometry ?? LocalMap.ImageMap.Geometry;

    private static ByteRange ValidatePlacement(MemoryLayoutBankLocator bank, FirmwareMapGeometry geometry,
        FirmwareRegion localRegion)
    {
        if (!geometry.Regions.Any(region => ReferenceEquals(region, localRegion)) ||
            localRegion.Kind != FirmwareRegionKind.CtrlRam || geometry.CapacityBytes != bank.Range.Length)
        {
            throw new MemoryLayoutDisplayProjectionException("Bank CtrlRAM attribution requires its exact local declaration.", nameof(localRegion));
        }
        ByteRange range = new(checked(bank.Range.Start + localRegion.Range.Start), localRegion.Range.Length);
        return bank.Range.Contains(range) ? range : throw new MemoryLayoutDisplayProjectionException(
            "Placed CtrlRAM declaration must remain inside its bank.", nameof(bank));
    }
}
