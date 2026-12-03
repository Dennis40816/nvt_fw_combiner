// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId);

    BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion);

    BuiltInFirmwareSourceResult<CtrlRamV2Route> ReadCtrlRamRoute(CtrlRamV2RouteKey key);

    BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId);
}

// Diagnostic projection only: declared facts do not admit an executable route.
internal sealed record BuiltInFirmwareToolRequest(
    string IcId, string BindingId, ImmutableDictionary<string, IcFactValue> Facts);

internal sealed record BuiltInFirmwareToolFacts(
    IcRuleSelection Selection, ImmutableArray<IcBuiltInInvocationFacts> Invocations);

internal sealed record IcBuiltInInvocationFacts(
    IcExternalInvocation Declaration,
    IcAddressedRange Stage,
    ImmutableArray<IcAddressedRange> MayRead,
    ImmutableArray<IcAddressedRange> MayWrite,
    ImmutableArray<IcBuiltInCommandFacts> Commands,
    ImmutableArray<IcBuiltInArtifactFacts> Artifacts);

internal sealed record IcBuiltInCommandFacts(
    string Id, IcToolParameters Parameters, ImmutableArray<IcBuiltInBlockFacts> Blocks);

internal sealed record IcBuiltInBlockFacts(IcStep Declaration, IcAddressedRange? From, IcAddressedRange? To);

internal sealed record IcBuiltInArtifactFacts(string Id, string? Basename, IcAddressedRange From);
