using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

internal enum UserRuleCheckKind
{
    InvalidFacts,
    WritePastOutputLength,
    InputTooShort,
    MissingRegion,
    ScriptNonZeroExit,
    ScriptTimedOut,
    InterpreterNotFound,
    InputUnreadable,
    UnknownIntegrity,
    OverlappingWrites,
    RestrictedRegionWrite,
    OutputLengthNotDeclared,
    IntegrityNotRecalculated,
    ScriptWriteOutsideDeclaredRange,
    ScriptLengthChanged,
    PaddingApplied,
    DpVersionUnreadable,
    ScriptInputCopyChanged,
    ScriptWarning,
}

// Each variant is unformatted evidence for the existing issue channel. CLI
// and report projections must not reclassify these facts or parse the text.
internal abstract record UserRuleCheckEvidence
{
    private UserRuleCheckEvidence() { }

    internal sealed record Invalid(string Reason) : UserRuleCheckEvidence;
    internal sealed record Write(FirmwareAddressedRange Location, long OutputLength) : UserRuleCheckEvidence;
    internal sealed record Read(UserRuleRead Request, long MissingLength) : UserRuleCheckEvidence
    {
        internal long FilledLength => Request.Padding is null ? 0 : MissingLength;
    }
    internal sealed record RegionReference(UserRuleRegionReference Reference) : UserRuleCheckEvidence;
    internal sealed record Overlap(
        string EarlierStepId, string LaterStepId, FirmwareAddressedRange Intersection) : UserRuleCheckEvidence;
    internal sealed record Access(
        string RegionId, RegionAccessKind AccessKind, FirmwareAddressedRange Intersection) : UserRuleCheckEvidence;
    internal sealed record Size(long RequestedLength, ImmutableArray<long> DeclaredSizes) : UserRuleCheckEvidence;
    internal sealed record Integrity(
        UserRuleIntegrity Declaration, FirmwareAddressedRange? Intersection) : UserRuleCheckEvidence;
    internal sealed record Script(
        string AddressSpaceId, UserRuleScriptOutcome Outcome,
        ImmutableArray<FirmwareAddressedRange> OutsideWrites) : UserRuleCheckEvidence;
    internal sealed record Naming(string MissingVersionText) : UserRuleCheckEvidence;
    internal sealed record ScriptMessage(string Message) : UserRuleCheckEvidence;
}

internal sealed record CompositionIssueUserRuleDetail(
    UserRuleCheckKind Kind, CompositionIssue Issue, UserRuleCheckEvidence Evidence) : CompositionIssueDetail;

internal sealed class UserRuleCheckResult(ImmutableArray<CompositionIssueReference> issues)
{
    internal ImmutableArray<CompositionIssueReference> Issues { get; } = issues;
    internal ImmutableArray<CompositionIssueReference> Failures =>
        [.. Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Error)];
    internal ImmutableArray<CompositionIssueReference> Warnings =>
        [.. Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Warning)];
    internal bool CanProduceOutput => !Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error);
}

internal static class UserRuleCheckCodes
{
    // Codes are explicit protocol values. Enum names, ordinals and English
    // descriptions are not a wire format. New codes need a behavioral witness.
    internal static (string Code, string Severity, string Message) Describe(UserRuleCheckKind kind)
    {
        return kind switch
        {
            UserRuleCheckKind.InvalidFacts => ("user-rule.facts.invalid", CompositionIssueSeverity.Error,
                "The supplied resolved facts are unsupported or inconsistent."),
            UserRuleCheckKind.WritePastOutputLength => ("user-rule.write.past-output-length", CompositionIssueSeverity.Error,
                "A declared write exceeds the effective output length."),
            UserRuleCheckKind.InputTooShort => ("user-rule.input.too-short", CompositionIssueSeverity.Error,
                "An input does not cover its requested read and has no declared padding."),
            UserRuleCheckKind.MissingRegion => ("user-rule.region.missing", CompositionIssueSeverity.Error,
                "A referenced region does not exist in the named address space."),
            UserRuleCheckKind.ScriptNonZeroExit => ("user-rule.script.nonzero-exit", CompositionIssueSeverity.Error,
                "A script returned a nonzero exit code."),
            UserRuleCheckKind.ScriptTimedOut => ("user-rule.script.timeout", CompositionIssueSeverity.Error,
                "A script timed out."),
            UserRuleCheckKind.InterpreterNotFound => ("user-rule.script.interpreter-not-found", CompositionIssueSeverity.Error,
                "The script interpreter was not found."),
            UserRuleCheckKind.InputUnreadable => ("user-rule.input.unreadable", CompositionIssueSeverity.Error,
                "An input could not be read."),
            UserRuleCheckKind.UnknownIntegrity => ("user-rule.integrity.unknown", CompositionIssueSeverity.Error,
                "An integrity declaration is unknown; it cannot be treated as none."),
            UserRuleCheckKind.OverlappingWrites => ("user-rule.write.overlap", CompositionIssueSeverity.Warning,
                "Two steps write overlapping target bytes; the later step wins."),
            UserRuleCheckKind.RestrictedRegionWrite => ("user-rule.region.restricted-write", CompositionIssueSeverity.Warning,
                "A write intersects a hidden or read-only region."),
            UserRuleCheckKind.OutputLengthNotDeclared => ("user-rule.output.length-not-declared", CompositionIssueSeverity.Warning,
                "The requested output length is not a declared IC size."),
            UserRuleCheckKind.IntegrityNotRecalculated => ("user-rule.integrity.not-recalculated", CompositionIssueSeverity.Warning,
                "Covered bytes are written without a matching subsequent integrity recalculation."),
            UserRuleCheckKind.ScriptWriteOutsideDeclaredRange => ("user-rule.script.outside-declared-range", CompositionIssueSeverity.Warning,
                "A script changed bytes outside its declared write ranges."),
            UserRuleCheckKind.ScriptLengthChanged => ("user-rule.script.length-changed", CompositionIssueSeverity.Warning,
                "A script changed the work image length."),
            UserRuleCheckKind.ScriptInputCopyChanged => ("user-rule.script.input-copy-changed", CompositionIssueSeverity.Warning,
                "A staged input copy changed; its changes were ignored."),
            UserRuleCheckKind.ScriptWarning => ("user-rule.script.warning", CompositionIssueSeverity.Warning,
                "A user script reported a warning."),
            UserRuleCheckKind.PaddingApplied => ("user-rule.input.padding-applied", CompositionIssueSeverity.Warning,
                "Declared padding fills the unavailable part of an input read."),
            UserRuleCheckKind.DpVersionUnreadable => ("user-rule.naming.dp-version-unreadable", CompositionIssueSeverity.Warning,
                "DP version-info is unreadable; the output name uses xxxx."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Undefined user-rule issue kind."),
        };
    }
}
