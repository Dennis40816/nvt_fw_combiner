using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Display-only localization of one canonical Support Matrix row.</summary>
internal sealed class SupportMatrixRowViewModel
{
    internal SupportMatrixRowViewModel(CanonicalSupportMatrixRow row, ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(text);
        IcId = row.Identity.IcId;
        WorkflowId = row.Identity.WorkflowId;
        WorkflowLabel = ShellTextResources.SupportMatrixWorkflowValue(WorkflowId, text.Language);
        IcCountLabel = ShellTextResources.SupportMatrixIcCountValue(row.Identity.IcCountVariant);
        MapVariant = row.Identity.MapVariant;
        AuthoringLabel = text.SupportMatrixAuthoringValue(row.Authoring.Value);
        ExecutionLabel = text.SupportMatrixExecutionValue(row.ExecutionState);
        PublicationLabel = text.SupportMatrixPublicationValue(row.Publication.Value);
        EvidenceLabel = text.SupportMatrixEvidenceValue(row.Evidence.Value);
        EvidenceStatus = row.Evidence.Value;
        HasBlocker = row.Blockers.Count != 0;
        BlockerLabel = HasBlocker
            ? string.Join(" + ", row.Blockers.Select(blocker => text.SupportMatrixBlockerValue(blocker.Kind)))
            : text.SupportMatrixNoBlockerLabel;
        DecisionSummary = $"{AuthoringLabel} · {ExecutionLabel} · {PublicationLabel} · {EvidenceLabel} · {BlockerLabel}";
        IsAuthoringAvailable = row.Authoring.Value == CapabilityAuthoringAvailability.Available;
        Fingerprint = row.CapabilityFingerprint;
        FingerprintDisplay = $"{Fingerprint[..12]}…";
        string blockerEvidence = HasBlocker ? string.Join("; ", row.Blockers.Select(Evidence)) : BlockerLabel;
        ProvenanceDetail =
            $"{text.SupportMatrixFingerprintLabel}: {Fingerprint} · " +
            $"{row.Authoring.DecisionId} ({row.Authoring.SourceReference}) · " +
            $"{row.Publication.DecisionId} ({row.Publication.SourceReference}) · " +
            $"{row.Evidence.DecisionId} ({row.Evidence.SourceReference})" +
            string.Concat(row.Blockers.Select(static blocker => $" · {blocker.Kind}: {Evidence(blocker)}"));
        AccessibleLabel =
            $"{IcId}, {WorkflowLabel}, {text.SupportMatrixIcCountLabel} {IcCountLabel}, " +
            $"{text.SupportMatrixMapVariantLabel} {MapVariant}, " +
            $"{text.SupportMatrixAuthoringLabel} {AuthoringLabel}, " +
            $"{text.SupportMatrixExecutionLabel} {ExecutionLabel}, " +
            $"{text.SupportMatrixPublicationLabel} {PublicationLabel}, " +
            $"{text.SupportMatrixEvidenceLabel} {EvidenceLabel}, " +
            $"{text.SupportMatrixBlockerLabel} {blockerEvidence}.";
    }

    public string IcId { get; }

    /// <summary>Stable workflow token used only for display grouping.</summary>
    public string WorkflowId { get; }

    public string WorkflowLabel { get; }

    public string IcCountLabel { get; }

    public string MapVariant { get; }

    public string AuthoringLabel { get; }

    public string ExecutionLabel { get; }

    public string PublicationLabel { get; }

    /// <summary>Localized evidence classification.</summary>
    public string EvidenceLabel { get; }

    /// <summary>Typed evidence retained for lossless matrix-cell aggregation.</summary>
    public CapabilityEvidenceStatus EvidenceStatus { get; }

    /// <summary>Compact localized authoring, publication, evidence, and blocker values.</summary>
    public string DecisionSummary { get; }

    public string Fingerprint { get; }

    public string FingerprintDisplay { get; }

    public string BlockerLabel { get; }

    public string ProvenanceDetail { get; }

    public string AccessibleLabel { get; }

    public bool IsAuthoringAvailable { get; }

    public bool HasBlocker { get; }

    private static string Evidence(CanonicalSupportMatrixBlocker blocker)
    {
        return $"{blocker.Code} ({blocker.SourceReference})";
    }
}
