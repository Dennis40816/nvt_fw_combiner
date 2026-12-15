using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>
/// Application-owned immutable General execution evidence retained by one exact accepted
/// compilation. Execution consumes this plan and never reconstructs admission from authoring input.
/// </summary>
public sealed record AcceptedGeneralExecutionPlan
{
    private readonly InputArtifactBinding[] _inputBindings;

    /// <summary>Creates one exact admitted General execution plan.</summary>
    public AcceptedGeneralExecutionPlan(
        GeneralAuthoringAdmissionResult admission,
        IEnumerable<InputArtifactBinding> inputBindings)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(inputBindings);
        if (!admission.IsAdmitted)
        {
            throw new ArgumentException(
                "A General execution plan requires one admitted authoring result.",
                nameof(admission));
        }

        _inputBindings = [.. inputBindings];
        if (_inputBindings.Any(static binding => binding is null) ||
            _inputBindings.Select(static binding => binding.AddressSpaceId)
                .Distinct(StringComparer.Ordinal).Count() != _inputBindings.Length)
        {
            throw new ArgumentException(
                "General execution bindings must be non-null and use unique address spaces.",
                nameof(inputBindings));
        }

        Admission = admission;
        InputBindings = Array.AsReadOnly(_inputBindings);
    }

    /// <summary>Exact admitted draft, limits, resources, and occupancy evidence.</summary>
    public GeneralAuthoringAdmissionResult Admission { get; }

    /// <summary>Exact compiler address-space bindings in canonical order.</summary>
    public IReadOnlyList<InputArtifactBinding> InputBindings { get; }
}
