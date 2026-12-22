// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    (VendorFooterReadResult Payload, VendorFooterIntent? Intent) ReadCtrlRamBaseFooter(string icId, ReadOnlySpan<byte> bytes);

    bool HasCtrlRamBranch(LegacyCombinerPostbuildCommandPlan plan);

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
