// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal IcBindingException Refusal(List<CompositionIssue> issues)
        {
            return Error(issues);
        }

        internal List<CompositionIssue> OperationOverlapIssues()
        {
            List<CompositionIssue> issues = [];
            if (selection.LaterWriteWins)
            {
                return issues;
            }

            V2CompositionPlanCompiler.ValidateOperationOverlaps(selection.Plan.UserMappings.IsEmpty ? Operations
                : [.. Operations.Where(static operation => operation.Kind != CompositionOperationKind.RunExternalProcessor)], issues);
            return issues;
        }
    }
}
