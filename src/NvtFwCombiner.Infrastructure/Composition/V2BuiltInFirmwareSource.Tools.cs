// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId)
    {
        return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Available(
            CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag(icId));
    }

    public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processorId);
        return Product(BuiltInPostbuildProfileCatalog.All.SingleOrDefault(profile => profile.ProcessorId == processorId),
            $"Postbuild[{processorId}]");
    }

    public BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return BuiltInTpFlashMapCatalog.TrySelect(icId, commonFwVersion, out TpFlashMapProfile? profile, out string? issue)
            ? new BuiltInFirmwareSourceResult<TpFlashMapProfile>.Available(profile!)
            : new BuiltInFirmwareSourceResult<TpFlashMapProfile>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, issue ?? $"TpFlashMap[{icId}]"));
    }

    public BuiltInFirmwareSourceResult<CtrlRamV2Route> ReadCtrlRamRoute(CtrlRamV2RouteKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Product(CtrlRamV2RouteRegistry.All.SingleOrDefault(route => route.Key == key), $"CtrlRamRoute[{key}]");
    }

    public BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processorId);
        return Product(ExternalCombinerInvocationCatalog.All.SingleOrDefault(profile => profile.ProcessorId == processorId),
            $"ExternalInvocation[{processorId}]");
    }

    private static BuiltInFirmwareSourceResult<T> Product<T>(T? value, string fact) where T : class
    {
        return value is null
            ? new BuiltInFirmwareSourceResult<T>.Refused(new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact))
            : new BuiltInFirmwareSourceResult<T>.Available(value);
    }
}
