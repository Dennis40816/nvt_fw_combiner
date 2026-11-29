using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Locks stable codes, deterministic publication order and fail-closed fact admission.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    /// <summary>Every typed code has an independent expected wire value and a behavior that actually emits it.</summary>
    [Fact]
    public void EveryStableCodeHasABehavioralWitness()
    {
        (UserRuleCheckKind Kind, string Code, UserRuleCheckRequest Request)[] witnesses = CodeWitnesses();

        Assert.Equal(Enum.GetValues<UserRuleCheckKind>(), witnesses.Select(static witness => witness.Kind));
        Assert.Equal(witnesses.Length, witnesses.Select(static witness => witness.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.All(witnesses, AssertCodeWitness);
    }

    /// <summary>An undefined code cannot silently acquire a fallback projection.</summary>
    [Fact]
    public void UndefinedIssueKindHasNoCode()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            _ = UserRuleCheckCodes.Describe((UserRuleCheckKind)int.MaxValue);
        });
    }

    /// <summary>Unsupported enum values, address spaces, lengths and identities never return an empty pass.</summary>
    [Fact]
    public void UnsupportedResolvedFactsFailClosed()
    {
        Assert.All(InvalidRequests(), static request =>
        {
            UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);
            Assert.False(actual.CanProduceOutput);
            Assert.Empty(actual.Warnings);
            AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.InvalidFacts,
                "user-rule.facts.invalid", CompositionIssueSeverity.Error, "request",
                new UserRuleCheckEvidence.Invalid(
                    "Resolved facts require valid lengths, named spaces, unique identities and defined enum values."), []);
        });
    }

    /// <summary>Filtering warnings and failures preserves the producer's documented total issue order.</summary>
    [Fact]
    public void DiagnosticOrderRetainsExecutionSequence()
    {
        UserRuleCheckRequest request = Request([Read(null), Write("z-first", 0, 2), Write("a-last", 1, 2)]) with
        {
            RequestedOutputLength = 24,
            DpVersion = UserRuleDpVersionStatus.Unreadable,
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.False(actual.CanProduceOutput);
        Assert.Equal(["user-rule.output.length-not-declared", "user-rule.input.unreadable",
            "user-rule.write.overlap", "user-rule.naming.dp-version-unreadable"], actual.Issues.Select(static issue => issue.Cause.Code));
        Assert.Equal(["output", "read", "a-last", "dp-version"], actual.Issues.Select(static issue => issue.Cause.SubjectId));
        Assert.Equal([actual.Issues[1]], actual.Failures);
        Assert.Equal([actual.Issues[0], actual.Issues[2], actual.Issues[3]], actual.Warnings);
    }

    /// <summary>Region, size and integrity declaration enumeration order cannot change diagnostic order.</summary>
    [Fact]
    public void LayoutDeclarationOrderDoesNotChangeDiagnostics()
    {
        UserRuleCheckRequest first = Request([Write("write", 0, 8)]) with
        {
            RequestedOutputLength = 24,
            Layout = Layout() with
            {
                Regions = [new UserRuleRegion("z", Range("flash", 4, 4), RegionAccessKind.Hidden),
                    new UserRuleRegion("a", Range("flash", 0, 4), RegionAccessKind.ReadOnly)],
                Integrity = [new UserRuleIntegrity("z-check", UserRuleIntegrityKind.Crc, [Range("flash", 4, 4)]),
                    new UserRuleIntegrity("a-check", UserRuleIntegrityKind.Checksum, [Range("flash", 0, 4)]),
                    new UserRuleIntegrity("z-unknown", UserRuleIntegrityKind.Unknown, []),
                    new UserRuleIntegrity("a-unknown", UserRuleIntegrityKind.Unknown, [])],
            },
        };
        UserRuleCheckRequest reordered = first with
        {
            Layout = first.Layout with
            {
                Sizes = [.. first.Layout.Sizes.Reverse()],
                Regions = [.. first.Layout.Regions.Reverse()],
                Integrity = [.. first.Layout.Integrity.Reverse()],
            },
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(first);
        UserRuleCheckResult other = UserRuleCheckClassifier.Classify(reordered);

        Assert.Equal(["output", "a-unknown", "z-unknown", "write", "write", "write", "write"],
            actual.Issues.Select(static issue => issue.Cause.SubjectId));
        Assert.Equal(["", "", "", "a", "z", "a-check", "z-check"], actual.Issues.Select(static issue => issue.Cause.Variant));
        Assert.Equal(actual.Issues.Select(static issue => issue.Cause), other.Issues.Select(static issue => issue.Cause));
        Assert.Equivalent(actual.Issues, other.Issues, strict: true);
        Assert.Equal(actual.CanProduceOutput, other.CanProduceOutput);
    }

    /// <summary>A published issue owns its locations rather than sharing a writable list with the caller.</summary>
    [Fact]
    public void PublishedLocationsAreReadOnlySnapshots()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(WithAccess(RegionAccessKind.Hidden));
        CompositionIssueReference issue = Assert.Single(actual.Issues);
        IList<CompositionIssueLocation> locations = Assert.IsType<IList<CompositionIssueLocation>>(issue.Locations, exactMatch: false);

        Assert.True(locations.IsReadOnly);
        _ = Assert.Throws<NotSupportedException>(locations.Clear);
        Assert.Equal([new CompositionIssueLocation("flash", operationId: "write", outputRange: new ByteRange(6, 2), regionId: "reserved")],
            issue.Locations);
    }

    private static void AssertCodeWitness((UserRuleCheckKind Kind, string Code, UserRuleCheckRequest Request) witness)
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(witness.Request);
        CompositionIssueReference issue = Assert.Single(actual.Issues);
        Assert.Equal(witness.Kind, Detail(issue).Kind);
        Assert.Equal(witness.Code, issue.Cause.Code);
        Assert.Equal(witness.Code, UserRuleCheckCodes.Describe(witness.Kind).Code);
        Assert.Equal(issue.Severity != CompositionIssueSeverity.Error, actual.CanProduceOutput);
    }

    private static (UserRuleCheckKind Kind, string Code, UserRuleCheckRequest Request)[] CodeWitnesses()
    {
        return
        [
            (UserRuleCheckKind.InvalidFacts, "user-rule.facts.invalid", Request([]) with { RequestedOutputLength = 0 }),
            (UserRuleCheckKind.WritePastOutputLength, "user-rule.write.past-output-length", Request([Write("write", 15, 2)])),
            (UserRuleCheckKind.InputTooShort, "user-rule.input.too-short", Request([Read(15)])),
            (UserRuleCheckKind.MissingRegion, "user-rule.region.missing", Request([new UserRuleStepFacts("lookup")
            {
                RegionReferences = [new UserRuleRegionReference("flash", "missing")],
            }])),
            (UserRuleCheckKind.ScriptNonZeroExit, "user-rule.script.nonzero-exit", ScriptFailure(UserRuleScriptStatus.NonZeroExit)),
            (UserRuleCheckKind.ScriptTimedOut, "user-rule.script.timeout", ScriptFailure(UserRuleScriptStatus.TimedOut)),
            (UserRuleCheckKind.InterpreterNotFound, "user-rule.script.interpreter-not-found", ScriptFailure(UserRuleScriptStatus.InterpreterNotFound)),
            (UserRuleCheckKind.InputUnreadable, "user-rule.input.unreadable", Request([Read(null)])),
            (UserRuleCheckKind.UnknownIntegrity, "user-rule.integrity.unknown", WithIntegrity(UserRuleIntegrityKind.Unknown)),
            (UserRuleCheckKind.OverlappingWrites, "user-rule.write.overlap", Request([Write("a", 0, 1), Write("b", 0, 1)])),
            (UserRuleCheckKind.RestrictedRegionWrite, "user-rule.region.restricted-write", WithAccess(RegionAccessKind.Hidden)),
            (UserRuleCheckKind.OutputLengthNotDeclared, "user-rule.output.length-not-declared", Request([]) with { RequestedOutputLength = 24 }),
            (UserRuleCheckKind.IntegrityNotRecalculated, "user-rule.integrity.not-recalculated", WithIntegrity(UserRuleIntegrityKind.Crc)),
            (UserRuleCheckKind.ScriptWriteOutsideDeclaredRange, "user-rule.script.outside-declared-range", ScriptSuccess(16, 16, [Range("flash", 0, 1)])),
            (UserRuleCheckKind.ScriptLengthChanged, "user-rule.script.length-changed", ScriptSuccess(16, 17, [])),
            (UserRuleCheckKind.PaddingApplied, "user-rule.input.padding-applied", Request([Read(15, 0)])),
            (UserRuleCheckKind.DpVersionUnreadable, "user-rule.naming.dp-version-unreadable", Request([]) with { DpVersion = UserRuleDpVersionStatus.Unreadable }),
            (UserRuleCheckKind.ScriptInputCopyChanged, "user-rule.script.input-copy-changed", ScriptCopyNotice()),
            (UserRuleCheckKind.ScriptWarning, "user-rule.script.warning", ScriptWarningNotice()),
        ];
    }

    private static UserRuleCheckRequest[] InvalidRequests()
    {
        UserRuleCheckRequest valid = Request([]);
        UserRuleRegion region = new("region", Range("flash", 0, 4), RegionAccessKind.Whole);
        UserRuleIntegrity integrity = new("check", UserRuleIntegrityKind.Crc, []);
        return
        [
            valid with { RequestedOutputLength = 0 },
            valid with { RequestedOutputLength = -1 },
            valid with { Layout = Layout() with { Capacity = 0 } },
            valid with { Layout = Layout() with { OutputAddressSpaceId = " " } },
            valid with { Layout = Layout() with { Sizes = [-1] } },
            valid with { Layout = Layout() with { Sizes = [16, 16] } },
            valid with { Layout = Layout() with { Sizes = default } },
            valid with { Layout = Layout() with { Regions = default } },
            valid with { Layout = Layout() with { Integrity = default } },
            valid with { Steps = default },
            valid with { DpVersion = (UserRuleDpVersionStatus)int.MaxValue },
            valid with { Layout = Layout() with { Regions = [region with { Access = (RegionAccessKind)int.MaxValue }] } },
            valid with { Layout = Layout() with { Regions = [region, region] } },
            valid with { Layout = Layout() with { Integrity = [integrity with { Kind = (UserRuleIntegrityKind)int.MaxValue }] } },
            valid with { Layout = Layout() with { Integrity = [integrity with { Coverage = default }] } },
            valid with { Layout = Layout() with { Integrity = [integrity, integrity] } },
            Request([new UserRuleStepFacts("same"), new UserRuleStepFacts("same")]),
            Request([new UserRuleStepFacts(" ")]),
            Request([new UserRuleStepFacts("default") { Writes = default }]),
            Request([new UserRuleStepFacts("default") { Reads = default }]),
            Request([new UserRuleStepFacts("default") { RegionReferences = default }]),
            Request([new UserRuleStepFacts("default") { RecalculatesIntegrityIds = default }]),
            Request([Read(-1)]),
            Request([Write("write", 0, 1) with { Writes = [Range("unresolved-space", 0, 1)] }]),
            Request([new UserRuleStepFacts("lookup") { RegionReferences = [new UserRuleRegionReference("", "region")] }]),
            Request([new UserRuleStepFacts("recompute") { RecalculatesIntegrityIds = ["missing"] }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome((UserRuleScriptStatus)int.MaxValue, null, null, null, []) }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 7, 16, 16, []) }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, null, 16, []) }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome(UserRuleScriptStatus.NonZeroExit, 0, 16, 16, []) }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, -1, []) }]),
            Request([new UserRuleStepFacts("script") { Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, default) }]),
            ScriptSuccess(16, 16, [Range("unresolved-space", 0, 1)]),
        ];
    }
}
