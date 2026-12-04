// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // Bindings, then the Reference source envelope, then mappings: one V2 stage order for the compiler
    // and the public runtime boundary.
    internal static IReadOnlyList<CompositionIssue> ValidateRuntimeReferenceRequest(IcRuleSelection selection,
        V2RuntimeReferenceReplaceCompileRequest request)
    {
        List<CompositionIssue> issues = [];
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceBindings(
            selection.Plan.Initial.Input!, selection.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, request, issues);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues).Issues;
        }

        if (request.SourceEnvelope is { } envelope &&
            (selection.Layout.SourceEnvelope is not { Reference: true } declared ||
             envelope.LayoutTemplateCapacity != selection.Layout.Size.Length ||
             envelope.UnexpectedLengthIssueCode != declared.Binding.UnexpectedLengthIssueCode ||
             !envelope.ExpectedOuterLengths.SequenceEqual(declared.Binding.ExpectedOuterLengths)))
        {
            return [V2CompositionPlanCompiler.RuntimeReferenceSourceEnvelopeIssue(selection.Plan.Initial.Input!)];
        }

        V2CompositionPlanCompiler.LoweredRegionAccess access = ProjectReferenceAdmissionAccess(selection);
        IcStep? processor = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .FirstOrDefault(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark));
        _ = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceMappings(selection.Plan.UserMappings[0].Input,
            CompositionAddressSpaceIds.OutputImage, selection.Plan.Kind == ExperienceIds.CtrlRamReplace,
            processor?.Id ?? processor?.Run, processor?.Sequence ?? int.MaxValue, selection.Layout.Size.Length!.Value,
            [.. access.RegionsById.Values], request, bindings, access, issues);
        return issues.Count == 0 ? [] : V2CompositionPlanCompileResult.Failed(issues).Issues;
    }

    // Admission consumes the same physical geometry and access projection as publication.
    internal static V2CompositionPlanCompiler.LoweredRegionAccess ProjectReferenceAdmissionAccess(IcRuleSelection selection)
    {
        IcFileResult<CompiledRegionAccessContract> projected = ProjectAccess(selection);
        if (projected is IcFileResult<CompiledRegionAccessContract>.Failure failure)
        {
            throw new IcBindingException(failure.Error);
        }
        CompiledRegionAccessContract access = ((IcFileResult<CompiledRegionAccessContract>.Success)projected).Value;
        // Successful physical access projection already admitted this geometry.
        FirmwareMapGeometry geometry = ((IcFileResult<FirmwareMapGeometry?>.Success)ProjectMemory(selection)).Value!;
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        return new V2CompositionPlanCompiler.LoweredRegionAccess(access,
            access.Requirements.ToDictionary(static requirement => requirement.RegionId,
                requirement => new V2CompositionPlanCompiler.ResolvedRegionAccessRule(regions[requirement.RegionId], requirement), StringComparer.Ordinal),
            regions);
    }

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
