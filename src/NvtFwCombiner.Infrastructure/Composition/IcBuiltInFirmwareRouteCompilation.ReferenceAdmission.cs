// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private static CompositionIssue? ValidateRuntimeReferenceMappings(IcRuleSelection selection, V2RuntimeReferenceReplaceCompileRequest request)
    {
        HashSet<string> sourceSlots = selection.Plan.UserMappings.Select(static policy => policy.Input).ToHashSet(StringComparer.Ordinal);
        V2ExplicitMappingInputBinding[] sources = [.. request.Bindings.Where(binding => sourceSlots.Contains(binding.SlotId))];
        HashSet<string> mapped = request.Mappings.Select(static mapping => mapping.SourceBindingId).ToHashSet(StringComparer.Ordinal);
        List<CompositionIssue> issues = [];
        V2CompositionPlanCompiler.ValidateRuntimeReferenceMappingCoverage(request.Mappings.Count,
            sources.Count(binding => mapped.Contains(binding.BindingId)), sources.Length, issues);
        IcStep? processor = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post).FirstOrDefault(step =>
            step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark));
        if (processor is not null)
        {
            V2CompositionPlanCompiler.ValidateRuntimeReferenceProcessorOrder(request.Mappings, int.MaxValue,
                processor.Id ?? processor.Run ?? selection.Plan.Id, issues);
        }
        return issues.FirstOrDefault();
    }
}
