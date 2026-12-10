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
        HashSet<string> active = ProjectActiveInputSlotIds(selection, contract);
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
                    CompiledInputArtifactClass.ReferenceImage => slot.ResolveCompositeReferenceCapacity(envelope.ActualSourceLength),
                    CompiledInputArtifactClass.DpFirmware => input.LengthRequirement is SourceViewCoverageInputLengthDefinition
                        ? slot : slot.ResolveSourceEnvelopeLength(envelope.ActualSourceLength),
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
        IcRuleSelection selection, IcViewContract contract, SourceEnvelopeExtent? sourceEnvelope)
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
        HashSet<string> active = ProjectActiveInputSlotIds(selection, contract);
        HashSet<string> inactiveSpaces = [.. contract.Bindings.Where(binding => !active.Contains(binding.Definition.SlotId))
            .Select(static binding => binding.Definition.AddressSpaceId)];
        foreach (IcPhysicalView view in contract.Views.Where(view => !inactiveSpaces.Contains(view.Space)))
        {
            // An operation region in an immutable input is source-only, like a V2 region-template-range view.
            // It must fit its declared input and grants no physical write access.
            if (selection.Layout.Inputs.TryGetValue(view.Space, out IcInput? sourceInput) && view.Range is IcEndpoint.Region source &&
                selection.Layout.Regions.TryGetValue(source.RegionId, out IcRegion? sourceRegion) &&
                sourceRegion.Origin == "operation" && sourceRegion.Space == view.Space)
            {
                if (!IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(sourceInput, source.Mark)
                    .Contains(IcRuleRanges.Resolve(selection.Layout, view.Range).Range))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.RegionOutsideLayout, selection.Plan.Mark, view.Id));
                }
                continue;
            }
            // An admitted full-container envelope is not a map-backed physical view.
            // Fixed slices, and reference Replace views, retain their canonical region chains.
            if (sourceEnvelope is not null && selection.Layout.SourceEnvelope is { Reference: false } &&
                view.Range is IcEndpoint.Region { Offset: 0, Length: null } root &&
                root.RegionId == sourceEnvelope.RootRegionId &&
                (view.Space == CompositionAddressSpaceIds.OutputImage || contract.Bindings.Any(binding =>
                    binding.SourceInput == sourceEnvelope.SourceSlotId && binding.Definition.AddressSpaceId == view.Space)))
            {
                continue;
            }
            ByteRange range = IcRuleRanges.Resolve(addressed, view.Range).Range;
            if (sourceEnvelope is not null)
            {
                range = IcSourceContracts.SourceReadRange(selection, view.Space, range, sourceEnvelope.ActualSourceLength);
            }
            if (!CompiledRegionAccessContract.TryResolveGoverningRegionChain(range, regions, out FirmwareRegion[] chain))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.RegionOutsideLayout, selection.Plan.Mark, view.Id));
            }
            views.Add(new CompiledResolvedPhysicalView(view.Id, view.Space, range, chain));
        }
        return new IcFileResult<CompiledRegionAccessContract>.Success(new CompiledRegionAccessContract(requirements, views));
    }
}
