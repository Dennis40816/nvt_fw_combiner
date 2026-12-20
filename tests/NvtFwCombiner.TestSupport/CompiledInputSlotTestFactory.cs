using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.TestSupport;

internal static class CompiledInputSlotTestFactory
{
    internal static CompiledInputSlotRequirement Create(
        string slotId,
        string role,
        CompiledInputArtifactClass artifactClass,
        bool required,
        CompiledInputSlotCardinality cardinality,
        IEnumerable<string> acceptedExtensions,
        CompiledInputLengthRequirement lengthRequirement,
        CompiledInputNormalization normalization)
    {
        var definition = new CompositionInputSlotDefinition(
            slotId,
            role,
            artifactClass,
            required,
            cardinality,
            acceptedExtensions,
            lengthRequirement,
            normalization);
        return new CompiledInputSlotRequirement(definition, lengthRequirement);
    }

    /// <summary>Creates a singleton four-byte reference input contract.</summary>
    internal static CompiledInputContract CreateInputContract()
    {
        return new CompiledInputContract(
            [Create(
                "input-slot",
                "input",
                CompiledInputArtifactClass.ReferenceImage,
                required: true,
                CompiledInputSlotCardinality.ExactlyOne,
                [".bin"],
                new CompiledExactResolvedMapCapacityInputLengthRequirement(4),
                new CompiledNoInputNormalization())],
            [new CompiledInputSpaceBinding(
                "input",
                "input-slot",
                CompiledInputInstancePolicy.Singleton)]);
    }
}
