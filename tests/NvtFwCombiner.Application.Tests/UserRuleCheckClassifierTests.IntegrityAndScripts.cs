using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Checks integrity declarations, observed script outcomes and naming fallback facts.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    /// <summary>CRC and checksum coverage both warn when no matching recalculation follows the write.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CoveredWriteWithoutRecalculationIsAWarning(int integrityKind)
    {
        UserRuleCheckRequest request = WithIntegrity((UserRuleIntegrityKind)integrityKind);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.IntegrityNotRecalculated,
            "user-rule.integrity.not-recalculated", CompositionIssueSeverity.Warning, "write",
            new UserRuleCheckEvidence.Integrity(request.Layout.Integrity[0], Range("flash", 6, 2)),
            [new CompositionIssueLocation("flash", operationId: "write", outputRange: new ByteRange(6, 2))], "check");
    }

    /// <summary>A matching subsequent recalculation satisfies the covered write.</summary>
    [Fact]
    public void MatchingLaterRecalculationClearsTheWarning()
    {
        UserRuleCheckRequest request = WithIntegrity(UserRuleIntegrityKind.Crc) with
        {
            Steps = [Write("write", 4, 4), new UserRuleStepFacts("recompute") { RecalculatesIntegrityIds = ["check"] }],
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Empty(actual.Issues);
    }

    /// <summary>A recalculation cannot cover a later mutation of its input bytes.</summary>
    [Fact]
    public void RecalculationBeforeTheWriteDoesNotClearTheWarning()
    {
        UserRuleCheckRequest request = WithIntegrity(UserRuleIntegrityKind.Crc) with
        {
            Steps = [new UserRuleStepFacts("recompute") { RecalculatesIntegrityIds = ["check"] }, Write("write", 4, 4)],
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Equal("user-rule.integrity.not-recalculated", Assert.Single(actual.Warnings).Cause.Code);
        Assert.True(actual.CanProduceOutput);
    }

    /// <summary>Recalculating a different declared integrity id cannot satisfy this one.</summary>
    [Fact]
    public void RecalculationMustMatchTheIntegrityIdentity()
    {
        UserRuleCheckRequest request = WithIntegrity(UserRuleIntegrityKind.Crc);
        request = request with
        {
            Layout = request.Layout with
            {
                Integrity = [.. request.Layout.Integrity, new UserRuleIntegrity("other", UserRuleIntegrityKind.Checksum, [])],
            },
            Steps = [Write("write", 4, 4), new UserRuleStepFacts("recompute") { RecalculatesIntegrityIds = ["other"] }],
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Equal("check", Assert.Single(actual.Warnings).Cause.Variant);
    }

    /// <summary>Known none integrity is distinct from unknown and has no recalculation requirement.</summary>
    [Fact]
    public void ExplicitNoneIntegrityHasNoDiagnostic()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(WithIntegrity(UserRuleIntegrityKind.None));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }

    /// <summary>Unknown integrity fails closed with its own identity even without coverage or writes.</summary>
    [Fact]
    public void UnknownIntegrityIsNeverTreatedAsNone()
    {
        UserRuleIntegrity unknown = new("opaque", UserRuleIntegrityKind.Unknown, []);
        UserRuleCheckRequest request = Request([]) with { Layout = Layout() with { Integrity = [unknown] } };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.False(actual.CanProduceOutput);
        Assert.Empty(actual.Warnings);
        AssertIssue(Assert.Single(actual.Failures), UserRuleCheckKind.UnknownIntegrity,
            "user-rule.integrity.unknown", CompositionIssueSeverity.Error, "opaque",
            new UserRuleCheckEvidence.Integrity(unknown, null), []);
    }

    /// <summary>Coverage in another address space cannot intersect output bytes.</summary>
    [Fact]
    public void IntegrityCoverageRetainsItsAddressSpace()
    {
        UserRuleCheckRequest request = Request([Write("write", 4, 4)]) with
        {
            Layout = Layout() with
            {
                Integrity = [new UserRuleIntegrity("source-check", UserRuleIntegrityKind.Crc, [Range("dp-input", 4, 4)])],
            },
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Empty(actual.Issues);
    }

    /// <summary>Every unsuccessful script status blocks output and retains the original outcome facts.</summary>
    [Theory]
    [InlineData(1, "user-rule.script.nonzero-exit")]
    [InlineData(2, "user-rule.script.timeout")]
    [InlineData(3, "user-rule.script.interpreter-not-found")]
    [InlineData(4, "user-rule.input.unreadable")]
    public void FailedScriptCannotProduceOutput(int status, string expectedCode)
    {
        UserRuleCheckRequest request = ScriptFailure((UserRuleScriptStatus)status);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.False(actual.CanProduceOutput);
        Assert.Empty(actual.Warnings);
        CompositionIssueReference failure = Assert.Single(actual.Issues);
        Assert.Equal(expectedCode, failure.Cause.Code);
        Assert.Equal(CompositionIssueSeverity.Error, failure.Severity);
        Assert.Equal("script", Detail(failure).Issue.OperationId);
        Assert.Equivalent(new UserRuleCheckEvidence.Script("flash", Assert.IsType<UserRuleScriptOutcome>(request.Steps[0].Script), []),
            Detail(failure).Evidence, strict: true);
    }

    /// <summary>Out-of-range script differences report only the uncovered portions as warnings.</summary>
    [Fact]
    public void ScriptDifferencesOutsideAllowanceAreWarnings()
    {
        UserRuleCheckRequest request = ScriptSuccess(16, 16, [Range("flash", 2, 8)]);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Failures);
        AssertIssue(Assert.Single(actual.Warnings), UserRuleCheckKind.ScriptWriteOutsideDeclaredRange,
            "user-rule.script.outside-declared-range", CompositionIssueSeverity.Warning, "script",
            new UserRuleCheckEvidence.Script("flash", Assert.IsType<UserRuleScriptOutcome>(request.Steps[0].Script),
                [Range("flash", 2, 2), Range("flash", 8, 2)]),
            [new CompositionIssueLocation("flash", operationId: "script", outputRange: new ByteRange(2, 2)),
             new CompositionIssueLocation("flash", operationId: "script", outputRange: new ByteRange(8, 2))]);
    }

    /// <summary>The union of adjacent declared ranges permits an observed script write spanning both.</summary>
    [Fact]
    public void ScriptMayWriteAcrossAdjacentAllowances()
    {
        UserRuleCheckRequest request = Request([new UserRuleStepFacts("script")
        {
            Writes = [Range("flash", 0, 4), Range("flash", 4, 4)],
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, [Range("flash", 0, 8)]),
        }]);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }

    /// <summary>Both script growth and shrinkage remain warnings with exact before and after lengths.</summary>
    [Theory]
    [InlineData(15)]
    [InlineData(17)]
    public void ScriptLengthChangeIsAWarning(long afterLength)
    {
        UserRuleCheckRequest request = ScriptSuccess(16, afterLength, []);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.ScriptLengthChanged,
            "user-rule.script.length-changed", CompositionIssueSeverity.Warning, "script",
            new UserRuleCheckEvidence.Script("flash", Assert.IsType<UserRuleScriptOutcome>(request.Steps[0].Script), []), [], operationId: "script");
    }

    /// <summary>A script can report both outside writes and a length change without blocking output.</summary>
    [Fact]
    public void ScriptLengthAndOutsideWritesAreBothRetained()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(ScriptSuccess(16, 17, [Range("flash", 16, 1)]));

        Assert.True(actual.CanProduceOutput);
        Assert.Equal(["user-rule.script.outside-declared-range", "user-rule.script.length-changed"],
            actual.Warnings.Select(static issue => issue.Cause.Code));
        Assert.Empty(actual.Failures);
    }

    /// <summary>An unreadable DP version produces the typed xxxx naming fallback warning.</summary>
    [Fact]
    public void DpVersionFailureWarnsAboutTheNamingFallback()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([]) with { DpVersion = UserRuleDpVersionStatus.Unreadable });

        Assert.True(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.DpVersionUnreadable,
            "user-rule.naming.dp-version-unreadable", CompositionIssueSeverity.Warning, "dp-version",
            new UserRuleCheckEvidence.Naming("xxxx"), []);
    }

    /// <summary>A readable or inapplicable DP version never invents a naming warning.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AvailableOrInapplicableDpVersionHasNoWarning(int status)
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([]) with { DpVersion = (UserRuleDpVersionStatus)status });

        Assert.Empty(actual.Issues);
    }
}
