// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AdmitRuntimeReferenceInputs()
        {
            List<CompositionIssue> issues = [];
            V2RuntimeReferenceReplaceCompileRequest replace = new(
                request.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                request.Mappings);
            Dictionary<string, V2ExplicitMappingInputBinding> bindings = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceBindings(
                selection.Plan.Initial.Input!, selection.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, replace, issues);
            if (issues.Count == 0)
            {
                foreach (ExplicitMapping mapping in request.Mappings)
                {
                    if (bindings.TryGetValue(mapping.SourceBindingId, out V2ExplicitMappingInputBinding? source))
                    {
                        V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceSourceRange(mapping, source.ExactLengthBytes, issues);
                    }
                }
            }
            if (issues.Count != 0)
            {
                throw Error(issues);
            }
        }

        private IcBindingException Error(List<CompositionIssue> issues)
        {
            IReadOnlyList<CompositionIssue> ordered = V2CompositionPlanCompileResult.Failed(issues).Issues;
            return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, ordered[0].Code)
            {
                CompilationIssues = [.. ordered],
            });
        }
    }
}
