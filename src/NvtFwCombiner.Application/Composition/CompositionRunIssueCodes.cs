namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable Application-owned run issue codes.</summary>
public static class CompositionRunIssueCodes
{
    /// <summary>A reopened input no longer matches its accepted content stamp.</summary>
    public const string InputArtifactContentSnapshotMismatch =
        "input.artifact.content-snapshot-mismatch";

    internal const string AbIntermediateExecutionFailed = "ab-merge.intermediate.execution-failed";
    internal const string OutputArtifactWriterUnavailable = "output.artifact-writer-unavailable";
    internal const string ExternalProcessorRequestInvalid = "external-processor.request.invalid";
    internal const string BankReferenceIdentityMismatch = "input.bank-reference.identity-mismatch";
    internal const string BankReferenceSliceMismatch = "input.bank-reference.slice-mismatch";

    /// <summary>The primary output and mandatory Dummy intermediate would share a destination.</summary>
    public const string AbIntermediatePathCollision = "ab-merge.intermediate.path-collision";

    /// <summary>The required intermediate delivery could not be published.</summary>
    public const string AbIntermediateCommitFailed = "ab-merge.intermediate.commit-failed";

    /// <summary>A failed delivery left an output path that could not be cleaned up.</summary>
    public const string AbIntermediateCleanupFailed = "ab-merge.intermediate.cleanup-failed";

    /// <summary>A Saved Rule diagnostic accompanies the selected rule.</summary>
    public const string SavedRuleNotice = "rule.saved.notice";
}
