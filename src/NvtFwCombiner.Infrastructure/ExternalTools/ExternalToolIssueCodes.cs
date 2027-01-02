namespace NvtFwCombiner.Infrastructure.ExternalTools;

internal static class ExternalToolIssueCodes
{
    internal const string ExecutableInvalid = "external-tool.executable.invalid";
    internal const string StagingPathEscape = "external-tool.staging.path-escape";
    internal const string ToolchainRuntimeSelectionBlocked = "toolchain-runtime.selection.blocked";
    internal const string RuntimeExportMissing = "runtime.export.missing";
    internal const string RuntimeTrustHashMismatch = "runtime.trust.hash-mismatch";
    internal const string RuntimeTrustProtocolInvalid = "runtime.trust.protocol-invalid";
    internal const string RuntimeTrustSignerInvalid = "runtime.trust.signer-invalid";
    internal const string ProcessorProtocolUnsupported = "external-processor.protocol.unsupported";
    internal const string LegacyCompiledPlanMissing = "legacy-combiner.compiled-plan.missing";
    internal const string ArgumentPathTooLong = "external-tool.argument-path.too-long";
    internal const string InvocationBindingMismatch = "external-tool.invocation.binding-mismatch";
    internal const string InvocationInputModeInvalid = "external-tool.invocation.input-mode.invalid";
    internal const string LegacyStagingProjectionConflict = "legacy-combiner.staging.projection-conflict";
    internal const string LegacyStagingRangeOutsideInput = "legacy-combiner.staging.range-outside-input";
    internal const string StagedFileRangeOutsideArtifact = "external-tool.staged-file.range-outside-artifact";
    internal const string StagedArtifactUnknown = "external-tool.staged-artifact.unknown";
    internal const string StagedArtifactUnused = "external-tool.staged-artifact.unused";
    internal const string StagedArtifactRangeOutsideArtifact = "external-tool.staged-artifact.range-outside-artifact";
    internal const string StagedArtifactModified = "external-tool.staged-artifact.modified";
    internal const string StagingUnexpectedDirectory = "external-tool.staging.unexpected-directory";
    internal const string StagingUnexpectedFile = "external-tool.staging.unexpected-file";
    internal const string UnexpectedOutputFile = "external-tool.unexpected-output-file";
    internal const string ProcessTimeout = "external-tool.process.timeout";
    internal const string ProcessFailed = "external-tool.process.failed";
    internal const string OutputLengthChanged = "external-tool.output-length.changed";
}
