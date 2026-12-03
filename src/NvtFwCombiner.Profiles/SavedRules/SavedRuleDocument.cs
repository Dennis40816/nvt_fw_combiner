using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

// These immutable declarations are not executable artifacts. The future switch
// must lower them through the existing planner and document lifecycle owners.
internal sealed record SavedRuleDocument(
    int SchemaVersion,
    string RuleId,
    string IcId,
    string LayoutId,
    string? BaseRuleId,
    string? IcContentHash,
    ImmutableArray<SavedRuleValue> Settings,
    ImmutableArray<SavedRuleInput> Inputs,
    ImmutableArray<SavedRuleStep> Pre,
    ImmutableArray<SavedRuleStep> Steps,
    ImmutableArray<SavedRuleStep> Post)
{
    internal ImmutableArray<SavedRuleSkippedScript> SkippedGlobalScripts { get; init; } = [];
}

internal sealed record SavedRuleSkippedScript(string Name, string Sha256);

internal sealed record SavedRuleValue(string Id, IcFactValue Value);

// File is an opaque reference. Parsing and binding never open it.
internal sealed record SavedRuleInput(string Id, string File);

internal abstract record SavedRuleStep
{
    private SavedRuleStep() { }

    internal sealed record BuiltIn(IcStep Declaration) : SavedRuleStep;

    internal sealed record Script(string Name, ImmutableArray<SavedRuleValue> Parameters) : SavedRuleStep
    {
        internal string? Phase { get; init; }
        internal string? Sha256 { get; init; }
        internal string? Language { get; init; }
        internal string? InputSlot { get; init; }
        internal int TimeoutSeconds { get; init; } = 60;
    }
}

// Authority is supplied by the caller, never by a claim in document text.
internal enum SavedRuleScope { UserRule, BuiltInRule }

internal enum SavedRuleDiagnosticCode
{
    MissingSchemaVersion,
    LegacyFormatUnsupported,
    InvalidSchemaVersion,
    NewerSchemaVersion,
    MissingMigration,
    InvalidMigration,
    InvalidYaml,
    MissingField,
    UnknownField,
    InvalidField,
    DuplicateId,
    MissingIc,
    MissingRule,
    MissingLayout,
    MissingSetting,
    AmbiguousSetting,
    MissingInput,
    MissingRegion,
    InvalidRange,
    InvalidAddressSpace,
    InvalidHistory,
    AliasCycle,
    DeprecatedId,
    ContentHashChanged,
    ContentHashUnavailable,
    ScriptOutsideUserRule,
    InvalidScope,
    UnknownIntegrity,
    MissingInvocation,
    LayoutDiagnostic,
}

internal enum SavedRuleDiagnosticClass { Notice, Block, NoOutput }

internal enum SavedRuleDiagnosticSeverity { Notice, Warning, Error }

internal sealed record SavedRuleDiagnostic(
    SavedRuleDiagnosticCode Code,
    string Subject,
    SourceMark Mark,
    SavedRuleScope Scope,
    string? Detail = null,
    IcFileError? Cause = null)
{
    internal SavedRuleDiagnosticClass Classification => Code switch
    {
        SavedRuleDiagnosticCode.ContentHashChanged or SavedRuleDiagnosticCode.ContentHashUnavailable => SavedRuleDiagnosticClass.Notice,
        SavedRuleDiagnosticCode.LayoutDiagnostic => SavedRuleDiagnosticClass.Block,
        SavedRuleDiagnosticCode.MissingSchemaVersion or SavedRuleDiagnosticCode.LegacyFormatUnsupported or
            SavedRuleDiagnosticCode.InvalidSchemaVersion or SavedRuleDiagnosticCode.NewerSchemaVersion or
            SavedRuleDiagnosticCode.MissingMigration or SavedRuleDiagnosticCode.InvalidMigration or
            SavedRuleDiagnosticCode.InvalidYaml or SavedRuleDiagnosticCode.MissingField or
            SavedRuleDiagnosticCode.UnknownField or SavedRuleDiagnosticCode.InvalidField or
            SavedRuleDiagnosticCode.DuplicateId or SavedRuleDiagnosticCode.MissingIc or
            SavedRuleDiagnosticCode.MissingRule or SavedRuleDiagnosticCode.MissingLayout or
            SavedRuleDiagnosticCode.MissingSetting or SavedRuleDiagnosticCode.AmbiguousSetting or
            SavedRuleDiagnosticCode.MissingInput or SavedRuleDiagnosticCode.MissingRegion or
            SavedRuleDiagnosticCode.InvalidRange or SavedRuleDiagnosticCode.InvalidAddressSpace or
            SavedRuleDiagnosticCode.InvalidHistory or SavedRuleDiagnosticCode.AliasCycle or
            SavedRuleDiagnosticCode.DeprecatedId or SavedRuleDiagnosticCode.ScriptOutsideUserRule or
            SavedRuleDiagnosticCode.InvalidScope or SavedRuleDiagnosticCode.UnknownIntegrity or
            SavedRuleDiagnosticCode.MissingInvocation => SavedRuleDiagnosticClass.NoOutput,
        _ => throw new InvalidOperationException("Unknown diagnostic code."),
    };

    internal SavedRuleDiagnosticSeverity Severity => Classification switch
    {
        SavedRuleDiagnosticClass.Notice => SavedRuleDiagnosticSeverity.Notice,
        SavedRuleDiagnosticClass.Block => Scope == SavedRuleScope.UserRule
            ? SavedRuleDiagnosticSeverity.Warning : SavedRuleDiagnosticSeverity.Error,
        SavedRuleDiagnosticClass.NoOutput => SavedRuleDiagnosticSeverity.Error,
        _ => throw new InvalidOperationException("Unknown diagnostic classification."),
    };

    internal static SavedRuleDiagnostic FromIc(IcFileError error, SavedRuleScope scope)
    {
        SavedRuleDiagnosticCode code = error.Code switch
        {
            IcFileErrorCode.UnknownField => SavedRuleDiagnosticCode.UnknownField,
            IcFileErrorCode.MissingField => SavedRuleDiagnosticCode.MissingField,
            IcFileErrorCode.DuplicateId => SavedRuleDiagnosticCode.DuplicateId,
            IcFileErrorCode.InvalidField or IcFileErrorCode.InvalidStepFields or
                IcFileErrorCode.UnsupportedStepKind => SavedRuleDiagnosticCode.InvalidField,
            IcFileErrorCode.EmptyDocument or IcFileErrorCode.InvalidIndentation or
                IcFileErrorCode.TabIndentation or IcFileErrorCode.DuplicateKey or
                IcFileErrorCode.AnchorNotAllowed or IcFileErrorCode.AliasNotAllowed or
                IcFileErrorCode.TagNotAllowed or IcFileErrorCode.MultipleDocuments or
                IcFileErrorCode.MultilineScalarNotAllowed or IcFileErrorCode.UnsupportedSyntax or
                IcFileErrorCode.InvalidScalar or IcFileErrorCode.InvalidFlowSequence or
                IcFileErrorCode.NestingTooDeep or IcFileErrorCode.InvalidHex or
                IcFileErrorCode.UnsignedOverflow or IcFileErrorCode.RangeOverflow or
                IcFileErrorCode.EmptyRange or IcFileErrorCode.EndBeforeStart or
                IcFileErrorCode.MissingAddressSpace or IcFileErrorCode.DanglingReference or
                IcFileErrorCode.RegionOutsideLayout or IcFileErrorCode.RegionOutsideParent or
                IcFileErrorCode.RegionPartitionDiscontinuity or IcFileErrorCode.RegionPartitionIncomplete or
                IcFileErrorCode.RegionParentCycle or IcFileErrorCode.InvalidCondition or
                IcFileErrorCode.MissingFact or IcFileErrorCode.NoVariant or
                IcFileErrorCode.AmbiguousVariant or IcFileErrorCode.InvalidDocument or
                IcFileErrorCode.UnsupportedPlan or IcFileErrorCode.InvalidCompilation or
                IcFileErrorCode.RuntimeSpecializationNotDeclared => SavedRuleDiagnosticCode.InvalidYaml,
            _ => throw new InvalidOperationException("Unknown IC diagnostic code."),
        };
        return new SavedRuleDiagnostic(code, error.Subject ?? "$", error.Mark, scope, Cause: error);
    }
}

internal sealed record SavedRuleResult<T>(T? Value, ImmutableArray<SavedRuleDiagnostic> Diagnostics) where T : class
{
    internal bool Succeeded => Value is not null && !Diagnostics.Any(static diagnostic => diagnostic.Severity == SavedRuleDiagnosticSeverity.Error);
}
