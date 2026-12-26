using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Captured effective format; generation is provenance, not a freshness comparison key.</summary>
public sealed record CompositionOutputFormatSummary(
    string FormatId, string DisplayName, long ConfigurationGeneration, string ConfigurationSourceSha256);

/// <summary>Actual compiled physical map identity and output-confirmation label; null label preserves ambiguous special names.</summary>
public sealed record CompositionOutputFlashMapSummary(string MapId, string? DisplayName);

/// <summary>One real accepted input binding, independent of delivery-file deduplication.</summary>
public sealed record CompositionOutputInputSummary(
    string BindingId, string SlotId, string SourceFileName, long SizeBytes,
    IReadOnlyList<long> ExpectedLengths, EventBufferFormatObservation? EventBufferFormat,
    AuthoringSlotLifecycle? InspectionLifecycle, string? InspectionIssueCode)
{
    /// <summary>Complete accepted input identity, shared with the bundle source manifest.</summary>
    public string Sha256 { get; init; } = string.Empty;

    /// <summary>Existing path-free inspection evidence for localized warning presentation.</summary>
    public CompiledInputArtifactInspectionResult? Inspection { get; init; }

    /// <summary>Existing non-blocking observation diagnostics, including version metadata warnings.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionAdvisory> InspectionAdvisories { get; init; } = [];
}

/// <summary>Path-free immutable confirmation facts. Output length is never the sum of input or bundle sizes.</summary>
public sealed record CompositionOutputConfirmationSummary(
    string IcId, string WorkflowId, TopologySelection? Topology, long OutputLengthBytes,
    CompositionOutputFormatSummary? Format, IReadOnlyList<CompositionOutputInputSummary> Inputs,
    bool HasGeneratedInputs)
{
    /// <summary>The exact authoring issue publication accepted for this confirmation; null means not recorded.</summary>
    public CompositionIssueSnapshot? IssueSnapshot { get; internal init; }

    /// <summary>Physical map captured from compilation; logical-output compositions deliberately have no map.</summary>
    public CompositionOutputFlashMapSummary? FlashMap { get; init; }

    /// <summary>Accepted Replace selector, retained without converting selector tokens into inferred topology.</summary>
    public IcNumberSelection? IcNumber { get; init; }

    /// <summary>Compiled map constraint; a cascade selection's count is a bound, not an observed exact count.</summary>
    public TopologyRequirement? TopologyRequirement { get; init; }
}

internal static class CompositionOutputConfirmationProjector
{
    internal static CompositionOutputConfirmationSummary Create(ActiveSessionSnapshot session,
        IReadOnlyList<InputArtifactBinding> bindings, bool hasGeneratedInputs,
        AbMergeFormatSelection? format, CompositionIssueSnapshot? issues)
    {
        ResolvedCapability capability = session.ExactCapability ??
            throw new InvalidOperationException("Confirmation requires an exact accepted capability.");
        CompiledComposition compiled = capability.CompiledComposition;
        List<CompositionOutputInputSummary> inputs = [];
        foreach (InputArtifactBinding binding in bindings)
        {
            AuthoringInputSlotStatus? status = binding.Status;
            FileStamp stamp = binding.AcceptedContentStamp!.Value;
            IReadOnlyList<long> expected = binding.AcceptedInspection?.ExpectedOuterLengths ?? [];
            inputs.Add(new(binding.AddressSpaceId, binding.BundleSlotId, binding.OriginalFileName!, stamp.AcceptedLength,
                Array.AsReadOnly(expected.ToArray()),
                AbMergeAuthoringExperience.ProjectEventBufferFormat(binding.AddressSpaceId, format),
                status?.InspectionLifecycle, status?.InspectionIssueCode)
            {
                Sha256 = stamp.Sha256,
                Inspection = binding.AcceptedInspection,
                InspectionAdvisories = Array.AsReadOnly(status?.InspectionAdvisories.ToArray() ?? []),
            });
        }
        return new(capability.Identity.IcId, session.WorkflowId,
            compiled.V2Details.Provenance.Context is IPhysicalCompilationContext map ? map.TopologySelection : null,
            compiled.Plan.AddressSpaces.Single(space => space.AddressSpaceId == compiled.Plan.OutputSpaceId).Length,
            format is null ? null : new(format.FormatId, format.DisplayName,
                format.ConfigurationGeneration, format.ConfigurationSourceSha256),
            Array.AsReadOnly(inputs.ToArray()), hasGeneratedInputs)
        {
            IssueSnapshot = issues,
            FlashMap = compiled.V2Details.Provenance.Context is IPhysicalCompilationContext physical
                ? new(physical.MapId, physical.DisplayName) : null,
            TopologyRequirement = compiled.V2Details.Provenance.Context is IPhysicalCompilationContext context
                ? context.TopologyRequirement : null,
            IcNumber = capability.CtrlRamExecutionPlan?.IcNumberSelection,
        };
    }
}
