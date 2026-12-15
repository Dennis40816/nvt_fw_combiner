// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    bool HasCtrlRamBranch(LegacyCombinerPostbuildCommandPlan plan)
    {
        return ReadCtrlRamRoute(new CtrlRamV2RouteKey(plan.Profile.IcId, plan.Profile.ProcessorId, plan.Branch))
            is BuiltInFirmwareSourceResult<CtrlRamV2Route>.Available;
    }

    BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength);

    BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number);

    BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
        CapabilityRouteIdentity identity, FirmwareArtifactPayload reference);

    AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference);
}

// Both sources supply declared associations and their existing compiler. No bundle id crosses this port.
internal sealed partial record BuiltInCtrlRamRoute(
    CapabilityRouteIdentity Identity,
    V2RuntimeReferenceReplaceSourceEnvelope? SourceEnvelope,
    MetadataPlanDefinition ReportMetadataPlan,
    Func<TopologySelection, FirmwareArtifactPayload, V2RuntimeReferenceReplaceCompileRequest,
        BuiltInFirmwareSourceResult<CompiledComposition>> Compile);

internal sealed record BuiltInAbCtrlRamRoute(
    CompiledComposition Layout,
    ByteRange LocalBankRange,
    int NativeCount,
    Func<IReadOnlyList<V2RuntimeReferenceBankReplaceRequest>, BuiltInFirmwareSourceResult<CompiledComposition>> Compile);
