using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner
{
    private static (V2LogicalOutputCompileRequest Request, IReadOnlyList<InputArtifactBinding> Bindings)
        CreateGeneralMergeMappings(GeneralMergeOutputInitializer initializer,
            GeneralAuthoringAdmissionResult admission)
    {
        GeneralMappingDraftState mappingDraft = admission.RequireAdmittedDraft();
        Dictionary<string, GeneralInputResource> resources = admission.InputResources.ToDictionary(
            static resource => resource.SlotId, StringComparer.Ordinal);
        List<ExplicitMapping> mappings = [];
        List<V2ExplicitMappingInputBinding> sources = [];
        List<InputArtifactBinding> bindings = [];
        for (int index = 0; index < mappingDraft.Rows.Count; index++)
        {
            GeneralMappingDraftRow input = mappingDraft.Rows[index];
            GeneralInputResource resource = resources[input.MappingId];
            string addressSpaceId = $"{input.MappingId}-input";
            sources.Add(new V2ExplicitMappingInputBinding(addressSpaceId, "source", resource.LengthBytes));
            bindings.Add(new InputArtifactBinding(addressSpaceId, input.MappingId, Path.GetFullPath(input.SourceReference)));
            mappings.Add(input.ToGeneralMergeMapping(index, addressSpaceId));
        }

        return (new V2LogicalOutputCompileRequest(initializer, sources, mappings), bindings);
    }
}
