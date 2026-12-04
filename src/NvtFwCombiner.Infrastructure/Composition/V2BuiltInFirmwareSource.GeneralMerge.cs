// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
        BuiltInGeneralMergeContractRequest request)
    {
        BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> result =
            ReadGeneralMergeContracts(request, out CompiledComposition? composition);
        return result is BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused refused
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<CompiledComposition>.Available(composition!);
    }
}
