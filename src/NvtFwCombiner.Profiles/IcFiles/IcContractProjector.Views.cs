// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    private static IcFileResult<CompiledInputContract> ProjectDeclaredInputs(
        IcRuleSelection selection, IcCompiledRulePlan compiled, IcViewContract contract,
        ImmutableArray<IcResolvedInput> resolvedInputs)
    {
        HashSet<string> grouped = [.. contract.Groups.SelectMany(static group => group.Definition.MemberSlotIds)];
        HashSet<string> active = [.. contract.Inputs.Where(input => input.Required ||
            (!grouped.Contains(input.SlotId) && selection.Plan.UsesInputs.Contains(input.SlotId, StringComparer.Ordinal)) ||
            selection.Facts.ContainsKey(input.SlotId)).Select(static input => input.SlotId)];
        long capacity = selection.Layout.Size.Length ?? compiled.Plan.AddressSpaces
            .First(space => space.AddressSpaceId == compiled.Plan.OutputSpaceId).Length;
        List<CompiledInputSlotRequirement> slots = [];
        foreach (CompositionInputSlotDefinition input in contract.Inputs.Where(input => active.Contains(input.SlotId)))
        {
            CompiledInputLengthRequirement length = V2CompositionPlanCompiler.ResolveInputLengthRequirement(input.LengthRequirement, capacity);
            CompiledInputSlotRequirement slot = new(input, length, forceRequired: !input.Required);
            if (input.ArtifactClass == CompiledInputArtifactClass.ReferenceImage && !selection.Layout.BankProcessing.IsEmpty)
            {
                slot = slot.ResolveCompositeReferenceCapacity(capacity);
            }
            if (compiled.SourceEnvelope is { } envelope && contract.Bindings.Any(binding =>
                binding.SourceInput == envelope.SourceSlotId && binding.Definition.SlotId == input.SlotId))
            {
                slot = input.ArtifactClass switch
                {
                    CompiledInputArtifactClass.ReferenceImage => slot.ResolveCompositeReferenceCapacity(envelope.ActualOutputLength),
                    CompiledInputArtifactClass.DpFirmware => slot.ResolveSourceEnvelopeLength(envelope.ActualOutputLength),
                    CompiledInputArtifactClass.TpFirmware or
                        CompiledInputArtifactClass.Auxiliary or CompiledInputArtifactClass.CtrlRamReplacement =>
                        throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, selection.Plan.Mark, "InputContract.SourceEnvelope")),
                    _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.UnsupportedPlan, selection.Plan.Mark, "InputContract.SourceEnvelope")),
                };
            }
            slots.Add(slot);
        }
        CompiledInputSelectionGroup[] groups = [.. contract.Groups.Select(group => new CompiledInputSelectionGroup(
            group.Definition, group.Applicable, group.Applicable.Where(active.Contains),
            Math.Min(group.Definition.MaximumSelected, group.Applicable.Length),
            group.Definition.MemberSlotIds.Except(group.Applicable, StringComparer.Ordinal).ToDictionary(
                static id => id, id => contract.Inputs.First(input => input.SlotId == id).NotApplicableReason ??
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark,
                        "InputContract.SelectionGroups.NotApplicableReasons", id)), StringComparer.Ordinal)))];
        CompiledInputSpaceBinding[] bindings;
        if (selection.Plan.Kind is ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralReplace)
        {
            if (resolvedInputs.IsDefaultOrEmpty)
            {
                return Missing<CompiledInputContract>(selection, "InputContract.SpaceBindings", "captured IC request input bindings are required");
            }
            bindings = [.. resolvedInputs.Select(input =>
            {
                IcInputBinding binding = contract.Bindings.FirstOrDefault(binding => binding.SourceInput == input.SlotId)
                    ?? throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, selection.Plan.Mark, input.SlotId));
                return new CompiledInputSpaceBinding(input.BindingId, binding.Definition.SlotId, binding.Definition.InstancePolicy);
            })];
        }
        else if (selection.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            string source = contract.Inputs[0].SlotId;
            bindings = [.. compiled.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(space => new CompiledInputSpaceBinding(space.AddressSpaceId, source, CompiledInputInstancePolicy.PerBinding))];
        }
        else
        {
            bindings = [.. contract.Bindings.Select(static binding => binding.Definition).Where(binding => active.Contains(binding.SlotId))];
        }
        return new IcFileResult<CompiledInputContract>.Success(new CompiledInputContract(slots, bindings, groups));
    }

    private static IcFileResult<CompiledRegionAccessContract> ProjectDeclaredAccess(
        IcRuleSelection selection, IcViewContract contract)
    {
        if (selection.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            return contract.Access.IsEmpty && contract.Views.IsEmpty
                ? new IcFileResult<CompiledRegionAccessContract>.Success(new CompiledRegionAccessContract([], []))
                : new IcFileResult<CompiledRegionAccessContract>.Failure(new IcFileError(IcFileErrorCode.UnsupportedPlan,
                    selection.Plan.Mark, "RegionAccessContract", "logical output cannot carry physical access or views"));
        }
        IcFileResult<FirmwareMapGeometry?> memory = ProjectMemory(selection);
        if (memory is IcFileResult<FirmwareMapGeometry?>.Failure failure)
        {
            return new IcFileResult<CompiledRegionAccessContract>.Failure(failure.Error);
        }
        FirmwareMapGeometry geometry = ((IcFileResult<FirmwareMapGeometry?>.Success)memory).Value
            ?? throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, "MemoryGeometry"));
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        List<CompiledRegionAccessRequirement> requirements = [];
        foreach (IcAccessRequirement access in contract.Access)
        {
            if (!regions.TryGetValue(access.RegionId, out FirmwareRegion? region))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, selection.Plan.Mark, access.RegionId));
            }
            _ = CompiledRegionAccessContract.TryResolveGoverningRegionChain(region.Range, regions, out FirmwareRegion[] chain);
            requirements.Add(new CompiledRegionAccessRequirement(access.RegionId, access.Access, access.Reason, access.AllowedRegions, chain));
        }
        List<CompiledResolvedPhysicalView> views = [];
        IcLayout addressed = selection.Layout.PhysicalRegions.IsEmpty ? selection.Layout : selection.Layout with
        {
            Regions = selection.Layout.PhysicalRegions.ToImmutableDictionary(static region => region.Id, StringComparer.Ordinal),
        };
        foreach (IcPhysicalView view in contract.Views)
        {
            ByteRange range = IcRuleRanges.Resolve(addressed, view.Range).Range;
            if (!CompiledRegionAccessContract.TryResolveGoverningRegionChain(range, regions, out FirmwareRegion[] chain))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.RegionOutsideLayout, selection.Plan.Mark, view.Id));
            }
            views.Add(new CompiledResolvedPhysicalView(view.Id, view.Space, range, chain));
        }
        return new IcFileResult<CompiledRegionAccessContract>.Success(new CompiledRegionAccessContract(requirements, views));
    }
}
