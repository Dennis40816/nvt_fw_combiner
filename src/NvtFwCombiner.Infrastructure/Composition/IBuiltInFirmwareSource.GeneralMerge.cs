// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
        BuiltInGeneralMergeContractRequest request);
}

internal sealed partial record BuiltInGeneralMergeContractRequest
{
    internal V2LogicalOutputCompileRequest ToLogicalOutputRequest()
    {
        return new V2LogicalOutputCompileRequest(Initializer,
            Sources.Select(static source => new V2ExplicitMappingInputBinding(
                source.AddressSpaceId, "source", source.Length)), Mappings);
    }
}
