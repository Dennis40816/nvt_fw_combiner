// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private CompositionOperation[] AdmitRuntimePostbuildPolicy(IcResolvedProcessor resolution, CompositionOperation processor)
        {
            HashSet<string> mappingIds = request.Mappings.Select(static mapping => mapping.MappingId).ToHashSet(StringComparer.Ordinal);
            CompositionOperation[] mappings = [.. Operations.Where(operation => mappingIds.Contains(operation.OperationId))];
            bool truncates = selection.Plan.UserMappings.Any(mapping =>
                selection.Layout.Inputs[mapping.Input].TooLong == "truncate-warning");
            int? chipCount = selection.Facts.TryGetValue("ic-count", out IcFactValue? count)
                ? checked((int)IcRuleSelector.ParseInteger(count)) : null;
            CompositionOperation admissionProcessor = resolution.Placement is null ? processor
                : IcContractProjector.ProjectPostbuildAdmissionProcessor(catalog, selection, processor);
            List<CompositionIssue> issues = [];
            V2CompositionPlanCompiler.ValidateRulePostbuildPolicy(selection.Layout.Size.Length!.Value, chipCount,
                truncates, resolution.Placement,
                request.Inputs.ToDictionary(static input => input.BindingId, static input => input.Length, StringComparer.Ordinal),
                mappings, [admissionProcessor], issues);
            if (issues.Count != 0)
            {
                throw Error(issues);
            }

            // Runtime mapping/version/processor/postbuild admission must precede IC source checks, as in V2.
            LowerSourceChecks();
            return mappings;
        }
    }
}
