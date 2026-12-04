// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private int NextOperationSequence()
        {
            return checked(Operations.Select(static operation => operation.Sequence).DefaultIfEmpty(-1).Max() + 1);
        }

        private int? DeclaredProcessorSequence(IcStep step)
        {
            return request.FirmwareVersionEdit is null ? step.Sequence : step.Sequence ?? int.MaxValue;
        }

        private void ValidateMappingProcessorOrder()
        {
            foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
                .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark)))
            {
                if (DeclaredProcessorSequence(step) is { } processorSequence)
                {
                    List<CompositionIssue> issues = [];
                    V2RuntimeReferenceAdmission.ValidateProcessorOrder(request.Mappings, processorSequence,
                        step.Id ?? step.Run ?? selection.Plan.Id, issues);
                    if (issues.Count != 0)
                    {
                        throw Error(IcFileErrorCode.InvalidCompilation, issues[0].Code);
                    }
                }
            }
        }
    }
}
