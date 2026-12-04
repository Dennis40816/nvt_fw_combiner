// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    // Failure selection uses the existing native readers; the inspector still owns admission.
    internal static bool MatchesBankReferenceNativeCount(IcRuleCatalog catalog, IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        try
        {
            int expected = checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"]));
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, reference);
            if (selection.Layout.BankProcessing.All(static bank => bank.AddressRebases.All(static rebase => rebase.Restore)))
            {
                string? tpCodeRegion = selection.Layout.Banks.First(static bank => bank.Id == "a-bank").TpCodeRegion;
                if (tpCodeRegion is null || !selection.Layout.Regions.TryGetValue(tpCodeRegion, out IcRegion? tp))
                {
                    return false;
                }
                (byte a, byte b) = V2CompositionPlanCompiler.ReadAbNativeCounts(reference, tp.Range.Start, views["b-bank"].Range.Start);
                return a == expected && b == expected;
            }
            IcRuleSelection local = SelectBankLocal(catalog, selection, "a-bank", IcNumberSelectionTokens.NumberSelectorTopology(expected));
            return ReadPartialBankCounts(selection, local, reference, views, expected).Values.All(count => count == expected);
        }
        catch (Exception exception) when (exception is IcBindingException or ArgumentException or OverflowException)
        {
            // An unreadable count cannot replace the original inspector refusal with another candidate's error.
            return false;
        }
    }

    private sealed partial class Compilation
    {
        private void AdmitRuntimeReferenceInputs()
        {
            IReadOnlyList<CompositionIssue> issues = IcContractProjector.ValidateRuntimeReferenceRequest(selection, new(
                request.Inputs.Select(static input => input is null ? null! : new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                request.Mappings));
            if (issues.Count != 0)
            {
                throw Error([.. issues]);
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
}
