// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal void AdmitBankSourceBindings(IcResolvedInput reference, IcBankReplaceRequest bank)
        {
            V2RuntimeReferenceReplaceCompileRequest replace = new(
                [new V2ExplicitMappingInputBinding(reference.BindingId, reference.SlotId, reference.Length),
                 .. bank.TpSources.Select(static source => new V2ExplicitMappingInputBinding(source.BindingId, source.SlotId, source.Length))],
                bank.Mappings);
            List<CompositionIssue> issues = [];
            _ = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceBindings(
                CompositionAddressSpaceIds.ReferenceBase, "ctrlram-source", CompositionAddressSpaceIds.OutputImage, replace, issues);
            if (issues.Count != 0)
            {
                throw Error(issues);
            }
        }
    }
}
