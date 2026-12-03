// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class RuntimeReferenceReplaceV2CompilationContext
{
    internal RuntimeReferenceReplaceV2CompilationContext(IcCompilationIdentity identity,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        IcPhysicalMapCompilationContext physical)
        : base(identity, resolvedMap)
    {
        AllowsConditionalProcessor = physical.AllowsConditionalProcessor;
        ProcessorWriteViewIds = physical.ProcessorWriteViewIds;
        SourceEnvelope = physical.SourceEnvelope;
    }
}
