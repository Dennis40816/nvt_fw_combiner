// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Retains the existing IC resolver result without replacing the physical context.</summary>
public sealed partial class IcPhysicalMapCompilationContext
{
    // Supplied only by the projection owner after exact selection, geometry and capture admission.
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? ResolvedMap { get; }
}
