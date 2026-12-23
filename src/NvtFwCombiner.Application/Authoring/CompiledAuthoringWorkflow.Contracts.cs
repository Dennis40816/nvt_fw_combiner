using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Compiler adapter used by one Application-owned fixed authoring workflow.</summary>
public interface ICompiledAuthoringWorkflowResolver
{
    /// <summary>Workflow identity permanently owned by this resolver.</summary>
    string WorkflowId { get; }

    /// <summary>Attaches workflow-owned observations once, using this inspection's captured bytes.</summary>
    AuthoringInputSlotStatus RetainInputObservations(
        ResolvedCapability capability,
        AuthoringInputSlotStatus status,
        ReadOnlyMemory<byte>? capturedBytes)
    {
        return status;
    }

    /// <summary>Returns the reviewed route and complete authoring membership before exact compilation.</summary>
    CompiledAuthoringWorkflowDiscovery Discover(string icId);

    /// <summary>Compiles one exact selected-input state without fallback.</summary>
    CompiledAuthoringWorkflowResolution ResolveExact(
        string icId,
        AuthoringRevision authoringRevision,
        long? prerequisiteLength,
        IReadOnlyCollection<string> selectedSlotIds);

    /// <summary>Compiles a definition-level discovery from captured immutable prerequisite bytes.</summary>
    CompiledAuthoringWorkflowResolution ResolveExact(
        string icId,
        AuthoringRevision authoringRevision,
        ReadOnlyMemory<byte> capturedPrerequisite,
        IReadOnlyCollection<string> selectedSlotIds)
    {
        return new CompiledAuthoringWorkflowResolution(null, [new CompositionIssue(
            "authoring.compilation.captured-prerequisite-unsupported",
            "This authoring resolver does not support captured prerequisite bytes.")]);
    }

    /// <summary>Compiles the complete captured batch through the workflow's existing exact resolver.</summary>
    CompiledAuthoringWorkflowResolution ResolveExact(
        string icId,
        AuthoringRevision authoringRevision,
        ReadOnlyMemory<byte> capturedPrerequisite,
        IReadOnlyCollection<string> selectedSlotIds,
        IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs)
    {
        return ResolveExact(icId, authoringRevision, capturedPrerequisite, selectedSlotIds);
    }

}

/// <summary>Reviewed pre-compilation facts exposed by a compiler adapter.</summary>
public sealed record CompiledAuthoringWorkflowDiscovery(
    ResolvedCapability? DiscoveryCapability,
    IReadOnlyList<string> AvailableSlotIds,
    string? CompilationPrerequisiteSlotId,
    ReviewedDiscoveryTransition? DiscoveryTransition = null,
    IReadOnlyList<CompiledAuthoringInputBinding>? AvailableInputBindings = null,
    ResolvedCapabilityRoute? DiscoveryRoute = null,
    InputSelectionPrerequisiteReason CompilationPrerequisiteReason = InputSelectionPrerequisiteReason.Unspecified);

/// <summary>One exact compiler result with its original issues retained.</summary>
public sealed record CompiledAuthoringWorkflowResolution(
    ResolvedCapability? Capability,
    IReadOnlyList<CompositionIssue> Issues,
    InputSelectionReadinessSnapshot? SelectionReadiness = null)
{
    /// <summary>True only when one exact compiled capability exists without issues.</summary>
    public bool Succeeded => Capability is not null && Issues.Count == 0;
}

/// <summary>One already-read immutable selected input supplied by a host adapter.</summary>
public sealed record CompiledAuthoringSelectedInput(
    string SlotId,
    string SelectedPathHint,
    ReadOnlyMemory<byte>? Bytes)
{
    /// <summary>The complete capture and its footer after <see cref="SplitVendorFooter"/>; <see cref="Bytes"/> is then the payload.</summary>
    internal (ReadOnlyMemory<byte> Source, InputVendorFooter Footer)? SplitSource { get; private init; }

    /// <summary>Removes a declared footer before any length selects a map or an output size.</summary>
    internal CompiledAuthoringSelectedInput SplitVendorFooter(
        ICanonicalDynamicCompilationAdapter declarations, string icId, string workflowId)
    {
        if (Bytes is not { } bytes || InputVendorFooter.Read(declarations, icId, workflowId, bytes.Span) is not { } footer)
        {
            return this;
        }
        ReadOnlyMemory<byte> source = bytes.ToArray();
        return this with { Bytes = source[..^VendorFooterReader.Length], SplitSource = (source, footer) };
    }
}

/// <summary>Compiler-owned slot identity and immutable input contract projected for authoring clients.</summary>
public sealed record CompiledAuthoringInputBinding(
    string SlotId,
    string AddressSpaceId,
    string Role = "",
    long? RequiredEndExclusive = null,
    IReadOnlyList<long>? ExpectedOuterLengths = null);

/// <summary>Application-owned picker projection for one authoring revision.</summary>
public sealed record CompiledAuthoringSelectionSnapshot(
    AuthoringCapabilityCatalogSnapshot Catalog,
    IReadOnlyList<InputSelectionMemberReadiness> Slots,
    IReadOnlyList<CompiledAuthoringInputBinding> InputBindings,
    IReadOnlyList<CompositionIssue> Issues);

/// <summary>Application-owned coherent inspection result for one exact selected batch.</summary>
public sealed record CompiledAuthoringInspectionBatch(
    AuthoringCapabilityCatalogSnapshot Catalog,
    IReadOnlyDictionary<string, AuthoringInputSlotStatus> Statuses,
    IReadOnlyList<CompositionIssue> Issues,
    MetadataInspectionSnapshot? MetadataInspection = null);

/// <summary>One exact selection and inspection atomically published to its owning session.</summary>
public sealed record CompiledAuthoringSessionPreparation(
    ActiveSessionSnapshot? Snapshot,
    CompiledAuthoringSelectionSnapshot Selection,
    CompiledAuthoringInspectionBatch? Inspection,
    AuthoringSessionIssue? SessionIssue)
{
    /// <summary>Per-slot AB facts published only after successful exact Config reinspection adoption.</summary>
    public IReadOnlyDictionary<string, AbMergeInputFacts> AbMergeFacts { get; init; } =
        System.Collections.Frozen.FrozenDictionary<string, AbMergeInputFacts>.Empty;

    /// <summary>True only when the exact inspected bytes are current and execution-ready.</summary>
    public bool Succeeded => SessionIssue is null &&
        !Selection.Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error) &&
        Inspection is not null &&
        Snapshot?.HasCurrentInputInspection == true;

    /// <summary>Exact compiler issues from selection or inspection, in their original order.</summary>
    public IReadOnlyList<CompositionIssue> Issues =>
        Inspection?.Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error) == true
            ? Inspection.Issues
            : Inspection is not null
                ?
                [
                    .. Inspection.Issues,
                    .. Inspection.Statuses.Values
                        .Where(static status =>
                            status.BlocksBuild &&
                            status.InspectionIssueCode is not null)
                        .Select(static status => status.Inspection?.AdmissionIssue ?? new CompositionIssue(
                            status.InspectionIssueCode!,
                            "The selected input failed its compiled artifact inspection.",
                            status.SlotId)),
                ]
                : Selection.Issues;
}
