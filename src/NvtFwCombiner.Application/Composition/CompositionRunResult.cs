using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Application-level preview or build result with report summary.</summary>
public sealed class CompositionRunResult : CompositionRunOutcome
{
    internal CompositionRunResult(
        CompositionExecutionStatus status,
        ReadOnlyMemory<byte> immutableOutputBytes,
        CompositionRunReport report,
        string? committedOutputId,
        string? inspectionOutputSpaceId,
        string? inspectionReferenceSpaceId,
        byte[]? inspectionReferenceBytes,
        ReadOnlyMemory<byte>? inspectionOutputBytes,
        string? outcomeStatus = null,
        GeneralMappingDraftState? acceptedGeneralMappingDraft = null,
        ResolvedCapability? resolvedCapability = null,
        IReadOnlyList<CompositionDeliveryArtifact>? deliveryArtifacts = null,
        bool isDeliveryComplete = true,
        string? deliveryFailureMessage = null,
        CompositionIssueSnapshotIdentity? issueSnapshotIdentity = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        bool hasInspection = inspectionReferenceBytes is not null;
        if ((inspectionOutputSpaceId is not null) != hasInspection ||
            (inspectionReferenceSpaceId is not null) != hasInspection ||
            inspectionOutputBytes.HasValue != hasInspection)
        {
            throw new ArgumentException(
                "Replace inspection requires output/reference space ids and before/after bytes together.");
        }

        IssueSnapshot = issueSnapshotIdentity is null ? null :
            CompositionIssueSnapshotProjector.ProjectSelectedFileIssues(issueSnapshotIdentity, report.Issues);
        Status = status;
        OutputBytes = immutableOutputBytes;
        Report = report;
        CommittedOutputId = string.IsNullOrWhiteSpace(committedOutputId) ? null : committedOutputId;
        OutcomeStatus = string.IsNullOrWhiteSpace(outcomeStatus)
            ? status.ToString()
            : outcomeStatus;
        AcceptedGeneralMappingDraft = acceptedGeneralMappingDraft;
        ResolvedCapability = resolvedCapability;
        DeliveryArtifacts = Array.AsReadOnly<CompositionDeliveryArtifact>(
            deliveryArtifacts is null ? [] : [.. deliveryArtifacts]);
        IsDeliveryComplete = isDeliveryComplete;
        DeliveryFailureMessage = deliveryFailureMessage;
        InspectionSnapshot = inspectionReferenceBytes is { } referenceBytes
            ? new CompositionRunInspectionSnapshot(
                report.RunId,
                inspectionOutputSpaceId!,
                inspectionReferenceSpaceId!,
                report.Output.Sha256,
                referenceBytes,
                inspectionOutputBytes!.Value)
            : null;
    }

    /// <summary>Execution status returned by the shared domain engine.</summary>
    public CompositionExecutionStatus Status { get; }

    /// <summary>True only when the shared composition engine completed successfully.</summary>
    public bool Succeeded => Status == CompositionExecutionStatus.Succeeded;

    /// <summary>Stable user-facing outcome category, including non-executed blocked/diagnostic outcomes.</summary>
    public string OutcomeStatus { get; }

    /// <summary>Output bytes for preview/build when execution succeeded.</summary>
    public ReadOnlyMemory<byte> OutputBytes { get; }

    /// <summary>
    /// In-memory reference/accepted-payload bytes when Replace execution produced a complete image, including
    /// an image later rejected by publication gates; optional footer bytes are outside the comparison.
    /// Returns <see langword="null"/> when unavailable.
    /// </summary>
    public CompositionRunInspectionSnapshot? InspectionSnapshot { get; }

    /// <summary>Application summary for UI, CLI, and regression tests; not the canonical v1 report artifact.</summary>
    public CompositionRunReport Report { get; }

    /// <summary>Build-start selected-file warnings bound to the accepted publication and exact run.</summary>
    public CompositionIssueSnapshot? IssueSnapshot { get; }

    /// <summary>Adapter-owned destination id when build committed output.</summary>
    public string? CommittedOutputId { get; }

    /// <summary>Profile that produced, or was selected for, this typed result.</summary>
    public string ProfileId => Report.ProfileId;

    /// <summary>Output size declared by the typed report.</summary>
    public long OutputSize => Report.Output.Size;

    /// <summary>Output SHA-256 declared by the typed report.</summary>
    public string OutputSha256 => Report.Output.Sha256;

    /// <summary>Output file name declared by the typed report.</summary>
    public string OutputFileName => Report.Output.FileName;

    /// <summary>Exact output-naming provenance accepted by the Application run.</summary>
    internal OutputNamingSummary? OutputNaming => Report.OutputNaming;

    /// <summary>Exact accepted General draft retained for Preview-to-Build reuse.</summary>
    public GeneralMappingDraftState? AcceptedGeneralMappingDraft { get; }

    /// <summary>Exact immutable capability consumed by this run.</summary>
    public ResolvedCapability? ResolvedCapability { get; }

    /// <summary>Every file delivered beside the primary output, in writer receipt order.</summary>
    public IReadOnlyList<CompositionDeliveryArtifact> DeliveryArtifacts { get; }

    /// <summary>Files a report must preserve, starting with the primary output and its null delivery.</summary>
    public IEnumerable<(string Path, CompositionDeliveryArtifact? Delivery)> CommittedFiles()
    {
        if (CommittedOutputId is { } primary)
        {
            yield return (primary, null);
            foreach (CompositionDeliveryArtifact file in DeliveryArtifacts)
            {
                yield return (file.OutputPath, file);
            }
        }
    }

    /// <summary>True when every selected additional delivery completed.</summary>
    public bool IsDeliveryComplete { get; }

    /// <summary>True when execution and all requested firmware deliveries succeeded.</summary>
    public bool DeliverySucceeded => Succeeded && IsDeliveryComplete;

    /// <summary>True when execution succeeded but an additional output was not delivered.</summary>
    public bool IsPartiallyDelivered => Succeeded && !IsDeliveryComplete;

    /// <summary>Operator-safe detail when the primary output committed but an additional delivery failed.</summary>
    public string? DeliveryFailureMessage { get; }

}
