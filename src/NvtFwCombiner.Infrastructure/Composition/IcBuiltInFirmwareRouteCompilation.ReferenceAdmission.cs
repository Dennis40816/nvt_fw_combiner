// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private static IReadOnlyList<CompositionIssue> ValidateRuntimeReferenceBindings(IcRuleSelection selection, V2RuntimeReferenceReplaceCompileRequest request)
    {
        List<CompositionIssue> issues = [];
        _ = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceBindings(selection.Plan.Initial.Input!,
            selection.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, request, issues);
        return issues.Count == 0 ? [] : V2CompositionPlanCompileResult.Failed(issues).Issues;
    }
}
