namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable Application-owned run issue codes.</summary>
public static class CompositionRunIssueCodes
{
    /// <summary>A user script changed the output length.</summary>
    public const string ScriptOutputLengthChanged = "composition.script.output-length-changed";

    /// <summary>The run requires current user script preparation.</summary>
    public const string ScriptPreparationRequired = "composition.script.preparation-required";

    /// <summary>The user script sequence was refused.</summary>
    public const string ScriptSequenceRefused = "composition.script.sequence-refused";

    /// <summary>The user script settings changed after preparation.</summary>
    public const string ScriptSettingsChanged = "composition.script.settings-changed";

    /// <summary>A required input binding is missing.</summary>
    public const string InputBindingMissing = "input.binding.missing";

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
}
