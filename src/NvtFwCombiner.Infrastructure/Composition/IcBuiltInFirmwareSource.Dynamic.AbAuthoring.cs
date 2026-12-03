// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition> ReadAbAuthoringDefinition(CapabilityRouteIdentity identity)
    {
        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = ReadDynamicRoute(identity);
        if (publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused(refused.Refusal);
        }
        if (identity.WorkflowId != ExperienceIds.AbMerge || FindDynamicPublication(identity) is not { } row)
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.ExactRoute");
        }
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> family = ReadMapBoundFamily(row);
        if (family is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused familyRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused(familyRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<List<IcRuleSelection>> selected = ReadMapBoundSelections(identity, row);
        if (selected is BuiltInFirmwareSourceResult<List<IcRuleSelection>>.Refused selectionRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused(selectionRefused.Refusal);
        }
        IcViewContract contract = FindCoveringMapBoundSelection(selected.Require())?.Contract ??
            throw new InvalidOperationException("Published map-bound inputs are required.");
        if (contract.Bindings.Length != contract.Inputs.Length || contract.Bindings.Any(static binding =>
            binding.Definition.InstancePolicy != CompiledInputInstancePolicy.Singleton))
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.SingletonBindings");
        }
        CanonicalCapabilityCompilationContract compiled = publication.Require().CompilationContract;
        string[] unofferedMembers = [.. compiled.SemanticBindingIds.Where(id => IcContractProjector.IsAuxiliaryGroupMember(contract, id))];
        List<CompiledAuthoringInputBinding> bindings = [];
        foreach (CompositionInputSlotDefinition input in contract.Inputs.Where(input => !unofferedMembers.Contains(input.SlotId, StringComparer.Ordinal)))
        {
            IcInputBinding[] spaces = [.. contract.Bindings.Where(binding => binding.Definition.SlotId == input.SlotId)];
            if (spaces is not [IcInputBinding space])
            {
                return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.SingletonBindings");
            }
            bindings.Add(new CompiledAuthoringInputBinding(input.SlotId, space.Definition.AddressSpaceId, input.Role));
        }
        FirmwareFamilyResolutionDefinition owner = family.Require();
        CompiledAuthoringInputBinding? tpA = null;
        CompiledAuthoringInputBinding? tpB = null;
        if (owner.AbFormatPolicy is { } format)
        {
            tpA = ResolveAbPrimary(format.PrimaryBindings.TpAStructureId, row.Profiles[0], bindings);
            tpB = ResolveAbPrimary(format.PrimaryBindings.TpBStructureId, row.Profiles[0], bindings);
        }
        try
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Available(new(compiled.ProfileId,
                compiled.ProfileVersion, compiled.TrustedDefinitionSha256, owner, bindings, tpA, tpB,
                compiled.SemanticBindingIds.Except(unofferedMembers, StringComparer.Ordinal), unofferedMembers));
        }
        catch (ArgumentException)
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.Declaration");
        }
    }

    private static CompiledAuthoringInputBinding? ResolveAbPrimary(string structureId, IcPublishedProfile profile,
        List<CompiledAuthoringInputBinding> bindings)
    {
        string[] spaces = [.. profile.MetadataPlan.Where(entry => entry.StructureId == structureId)
            .Select(static entry => entry.SpaceId).OfType<string>().Distinct(StringComparer.Ordinal)];
        CompiledAuthoringInputBinding[] matches = [.. bindings.Where(binding => spaces.Contains(binding.AddressSpaceId, StringComparer.Ordinal))];
        return matches is [CompiledAuthoringInputBinding match] ? match : null;
    }
}
