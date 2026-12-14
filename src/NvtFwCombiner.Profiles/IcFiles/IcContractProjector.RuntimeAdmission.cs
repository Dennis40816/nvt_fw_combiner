// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

// A runtime publication reselects the same declaration from its catalog and request facts.
// Only that selection and the original immutable bindings and mappings share this admission.
internal sealed class IcRuntimeReferenceInputs
{
    private readonly IcRuleSelection _selection;

    private IcRuntimeReferenceInputs(IcRuleSelection selection, V2RuntimeReferenceReplaceCompileRequest request)
    {
        _selection = selection;
        Request = request;
        Inputs = [.. request.Bindings.Select(static binding =>
            new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))];
        Mappings = [.. request.Mappings];
    }

    internal V2RuntimeReferenceReplaceCompileRequest Request { get; }
    internal ImmutableArray<IcResolvedInput> Inputs { get; }
    internal ImmutableArray<ExplicitMapping> Mappings { get; }

    internal static IcFileResult<IcRuntimeReferenceInputs> Admit(IcRuleSelection selection,
        V2RuntimeReferenceReplaceCompileRequest request)
    {
        IReadOnlyList<CompositionIssue> issues = IcContractProjector.ValidateRuntimeReferenceRequest(selection, request);
        return issues.Count == 0
            ? new IcFileResult<IcRuntimeReferenceInputs>.Success(new IcRuntimeReferenceInputs(selection, request))
            : new IcFileResult<IcRuntimeReferenceInputs>.Failure(new IcFileError(
                IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, issues[0].Code)
            {
                CompilationIssues = [.. issues],
            });
    }

    internal bool Matches(IcRuleSelection selection, IcRuleCompileRequest request)
    {
        return Mappings == request.Mappings && Inputs.SequenceEqual(request.Inputs) &&
            ReferenceEquals(_selection.Ic, selection.Ic) && _selection.Binding.Id == selection.Binding.Id &&
            _selection.Layout.Id == selection.Layout.Id && _selection.Plan.Id == selection.Plan.Id &&
            _selection.Facts.SequenceEqual(selection.Facts);
    }
}

internal static partial class IcContractProjector
{
    // Bindings, then the Reference source envelope, then mappings: one V2 stage order for the compiler
    // and the public runtime boundary.
    internal static IReadOnlyList<CompositionIssue> ValidateRuntimeReferenceRequest(IcRuleSelection selection,
        V2RuntimeReferenceReplaceCompileRequest request)
    {
        List<CompositionIssue> issues = [];
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(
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
            return [RuntimeReferenceMappingAdmission.RuntimeReferenceSourceEnvelopeIssue(selection.Plan.Initial.Input!)];
        }

        LoweredRegionAccess access = ProjectReferenceAdmissionAccess(selection);
        IcStep? processor = selection.ActiveIntegritySteps.FirstOrDefault();
        _ = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceMappings(selection.Plan.UserMappings[0].Input,
            CompositionAddressSpaceIds.OutputImage, selection.Plan.Traits.IsCtrlRam,
            processor?.Id ?? processor?.Run, processor?.Sequence ?? int.MaxValue, selection.Layout.Size.Length!.Value,
            [.. access.RegionsById.Values], request, bindings, access, issues);
        return issues.Count == 0 ? [] : V2CompositionPlanCompileResult.Failed(issues).Issues;
    }

    // Admission consumes the same physical geometry and access projection as publication.
    internal static LoweredRegionAccess ProjectReferenceAdmissionAccess(IcRuleSelection selection)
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
        return new LoweredRegionAccess(access,
            access.Requirements.ToDictionary(static requirement => requirement.RegionId,
                requirement => new ResolvedRegionAccessRule(regions[requirement.RegionId], requirement), StringComparer.Ordinal),
            regions);
    }

    internal static CompositionOperation ProjectPostbuildAdmissionProcessor(
        IcRuleCatalog catalog, IcRuleSelection selection, CompositionOperation processor)
    {
        LoweredRegionAccess access = ProjectReferenceAdmissionAccess(selection);
        string[] writeViews = ProjectProcessorWriteViews(catalog, selection, access.Contract, access.RegionsById);
        ExternalProcessorInvocation declared = processor.ExternalProcessorInvocation!;
        // Admission uses the same canonical views retained by the existing context projection.
        // The execution operation keeps its count-resolved IC write ranges and is narrowed as before.
        ExternalProcessorInvocation invocation = new(declared.ProcessorId, declared.ToolBindingId,
            declared.AllowedReadRanges, writeViews.Select(id => access.Contract.ResolvedViews.First(view => view.ViewId == id).Range));
        return CompositionOperation.RunExternalProcessor(processor.OperationId, processor.Sequence,
            processor.TargetSpaceId, processor.TargetRange, invocation, processor.OverlapPolicy, processor.Reason, processor.Provenance);
    }
}
