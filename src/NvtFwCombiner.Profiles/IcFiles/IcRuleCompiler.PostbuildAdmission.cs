// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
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

internal static partial class IcContractProjector
{
    internal static CompositionOperation ProjectPostbuildAdmissionProcessor(
        IcRuleCatalog catalog, IcRuleSelection selection, CompositionOperation processor)
    {
        V2CompositionPlanCompiler.LoweredRegionAccess access = ProjectReferenceAdmissionAccess(selection);
        FirmwareMapGeometry geometry = ((IcFileResult<FirmwareMapGeometry?>.Success)ProjectMemory(selection)).Value!;
        string[] writeViews = ProjectProcessorWriteViews(catalog, selection, access.Contract, geometry);
        ExternalProcessorInvocation declared = processor.ExternalProcessorInvocation!;
        // Admission uses the same canonical views retained by the existing context projection.
        // The execution operation keeps its count-resolved IC write ranges and is narrowed as before.
        ExternalProcessorInvocation invocation = new(declared.ProcessorId, declared.ToolBindingId,
            declared.AllowedReadRanges, writeViews.Select(id => access.Contract.ResolvedViews.First(view => view.ViewId == id).Range));
        return CompositionOperation.RunExternalProcessor(processor.OperationId, processor.Sequence,
            processor.TargetSpaceId, processor.TargetRange, invocation, processor.OverlapPolicy, processor.Reason, processor.Provenance);
    }
}
