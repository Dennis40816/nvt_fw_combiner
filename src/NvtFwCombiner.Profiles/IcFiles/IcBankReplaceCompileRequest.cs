// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

// The caller captures bytes once. Neither this request nor its local slices enter a catalog or cache.
internal sealed record IcBankReplaceCompileRequest(
    IcRuleCompileRequest BaseRequest, FirmwareArtifactPayload Reference,
    IcResolvedInput ReferenceBinding, TopologySelection Topology,
    ImmutableArray<IcBankReplaceRequest> Banks);

internal sealed record IcBankReplaceRequest(
    string BankInstanceId, ImmutableArray<ExplicitMapping> Mappings,
    ImmutableArray<IcResolvedInput> TpSources, IcResolvedProcessor Processor)
{
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
}
