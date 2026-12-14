using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner
{
    internal static (
        IReadOnlyList<ExplicitMapping> Mappings,
        IReadOnlyList<AddressSpace> Spaces,
        IReadOnlyList<InputArtifactBinding> Bindings) CreateGeneralMergeMappings(
        GeneralAuthoringAdmissionResult admission)
    {
        GeneralMappingDraftState mappingDraft = admission.RequireAdmittedDraft();
        Dictionary<string, GeneralInputResource> resources = admission.InputResources.ToDictionary(
            static resource => resource.SlotId, StringComparer.Ordinal);
        List<ExplicitMapping> mappings = [];
        List<AddressSpace> spaces = [];
        List<InputArtifactBinding> bindings = [];
        for (int index = 0; index < mappingDraft.Rows.Count; index++)
        {
            GeneralMappingDraftRow input = mappingDraft.Rows[index];
            GeneralInputResource resource = resources[input.MappingId];
            string addressSpaceId = $"{input.MappingId}-input";
            spaces.Add(new AddressSpace(addressSpaceId, resource.LengthBytes, AddressSpaceMutability.Immutable));
            bindings.Add(new InputArtifactBinding(addressSpaceId, input.MappingId, Path.GetFullPath(input.Source.Reference)));
            mappings.Add(input.ToGeneralMergeMapping(index, addressSpaceId));
        }

        return (mappings, spaces, bindings);
    }
}
