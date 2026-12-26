// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        string icId, V2LogicalOutputCompileRequest request);

    BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
        string icId, V2LogicalOutputCompileRequest request);
}
