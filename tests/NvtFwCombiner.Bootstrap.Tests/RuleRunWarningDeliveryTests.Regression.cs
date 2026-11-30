// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Final-byte length warnings and publication evidence retain their actual scope.</summary>
public sealed partial class RuleRunWarningDeliveryTests
{
    /// <summary>A pre-script message with no coordinates never becomes an output-image range.</summary>
    [Fact]
    public void PreScriptMessageWithoutCoordinatesKeepsLocationsEmpty()
    {
        ExecutedRunRule executed = WithScript(Output(16, 16), UserScriptPhase.Pre, 8, 8,
            [], [new UserScriptWarning(UserScriptWarningCode.Script, "Inspect the input.")]);

        CheckedRunRule checks = new SavedRunCheckPolicy().Check(executed, new RuleRunSavedFacts([16], [], [], false), []);

        CompositionIssueReference warning = Assert.Single(checks.CheckEvidence);
        Assert.Equal("user-rule.script.warning", warning.Cause.Code);
        Assert.Empty(warning.Locations);
        Assert.Null(warning.Cause.Location);
        Assert.Null(checks.Blocker);
    }

    /// <summary>After shrinking an image, length and message warnings do not claim the old image extent.</summary>
    [Fact]
    public void PostScriptShrinkDoesNotInventWarningRanges()
    {
        ExecutedRunRule executed = WithScript(Output(32, 1), UserScriptPhase.Post, 32, 1,
            [], [new UserScriptWarning(UserScriptWarningCode.Script, "Inspect the result.")]);

        CheckedRunRule checks = new SavedRunCheckPolicy().Check(executed, new RuleRunSavedFacts([32], [], [], false), []);

        Assert.Equal(["user-rule.output.length-not-declared", "user-rule.script.length-changed", "user-rule.script.warning"],
            checks.CheckEvidence.Select(static issue => issue.Cause.Code));
        Assert.All(checks.CheckEvidence, static warning => Assert.Empty(warning.Locations));
        Assert.Null(checks.Blocker);
        Assert.Equal(1, checks.Executed.Execution.OutputBytes.Length);
    }

    /// <summary>A changed input copy identifies its slot without claiming every byte in that input.</summary>
    [Fact]
    public void ChangedInputCopyRetainsSlotWithoutInventingRange()
    {
        ExecutedRunRule executed = WithScript(Output(32, 32), UserScriptPhase.Post, 32, 32, ["source"], []);

        CheckedRunRule checks = new SavedRunCheckPolicy().Check(executed, new RuleRunSavedFacts([32], [], [], false), []);

        CompositionIssueReference warning = Assert.Single(checks.CheckEvidence);
        Assert.Equal("user-rule.script.input-copy-changed", warning.Cause.Code);
        CompositionIssueLocation location = Assert.Single(warning.Locations);
        Assert.Equal("source", location.AddressSpaceId);
        Assert.Equal("source", location.SlotId);
        Assert.Null(location.SourceRange);
        Assert.Null(location.OutputRange);
        Assert.Null(checks.Blocker);
    }

    /// <summary>The size warning compares the adopted script output, independently of plan capacity.</summary>
    [Theory]
    [InlineData(32, 48, true)]
    [InlineData(64, 64, false)]
    public void FinalOutputLengthDeterminesDeclaredSizeWarning(long declaredSize, int finalLength, bool warningExpected)
    {
        ExecutedRunRule executed = WithScript(Output(32, finalLength), UserScriptPhase.Post, 32, finalLength, [], []);

        CheckedRunRule checks = new SavedRunCheckPolicy().Check(executed, new RuleRunSavedFacts([declaredSize], [], [], false), []);

        Assert.Equal(warningExpected, checks.CheckEvidence.Any(static issue => issue.Cause.Code == "user-rule.output.length-not-declared"));
        Assert.Contains(checks.CheckEvidence, static issue => issue.Cause.Code == "user-rule.script.length-changed");
        Assert.Null(checks.Blocker);
        Assert.Equal(finalLength, checks.Executed.Execution.OutputBytes.Length);
    }

    /// <summary>Observed growth cannot make an out-of-plan write pass its existing fatal bound.</summary>
    [Fact]
    public void FinalOutputGrowthDoesNotRelaxWritePastOutputLength()
    {
        UserRuleCheckRequest request = new(new UserRuleResolvedLayout("output-image", 32, [64], [], []),
            [new UserRuleStepFacts("write") { Writes = [Range("output-image", 32, 1)] }],
            RequestedOutputLength: 32, FinalOutputLength: 64);

        UserRuleCheckResult checks = UserRuleCheckClassifier.Classify(request);

        Assert.False(checks.CanProduceOutput);
        Assert.Empty(checks.Warnings);
        Assert.Equal("user-rule.write.past-output-length", Assert.Single(checks.Failures).Cause.Code);
    }

    /// <summary>General Merge accepts a positive requested capacity outside IC sizes without warning exit ten.</summary>
    [Fact]
    public async Task GeneralRequestedOutputLengthDoesNotCreateSizeWarningOrExitTen()
    {
        ExecutedRunRule executed = Output(48, 48, ExperienceIds.GeneralMerge);
        CheckedRunRule checks = new SavedRunCheckPolicy().Check(executed, new RuleRunSavedFacts([32], [], [], false), []);
        RuleRunReport report = new("rule", 1, "fingerprint", "image.bin", checks.Issues, [], DateTimeOffset.UnixEpoch)
        {
            CheckEvidence = checks.CheckEvidence,
        };
        RuleRunResult.Completed result = new(report, CompositionOutputCommitReceipt.CreateLoose("image.bin", "image.bin", executed.Execution.OutputBytes.Span));
        using StringWriter stdout = new();

        int exitCode = await RunCliCommandHandler.RunAsync(["rule.yaml"], new ResultService(result), stdout, TestContext.Current.CancellationToken);

        Assert.Null(checks.Blocker);
        Assert.Empty(checks.Issues);
        Assert.Empty(checks.CheckEvidence);
        Assert.Equal(0, exitCode);
        using JsonDocument json = JsonDocument.Parse(stdout.ToString());
        Assert.Empty(json.RootElement.GetProperty("issues").EnumerateArray());
        Assert.Empty(json.RootElement.GetProperty("evidence").EnumerateArray());
    }

    private static ExecutedRunRule Output(long capacity, int finalLength, string experience = ExperienceIds.StandardMerge)
    {
        ExecutedRunRule original = Executed("ScriptWarning");
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", capacity, 0),
            [new AddressSpace("output-image", capacity, AddressSpaceMutability.Mutable)], []);
        RuleRunAdmissionState authority = original.Compilation.Admission.Authority;
        AdmittedRunRule admission = original.Compilation.Admission with
        {
            Authority = authority with { Preparation = authority.Preparation with { ExperienceId = experience } },
        };
        return original with
        {
            Compilation = original.Compilation with { Plan = plan, Admission = admission },
            Execution = CompositionExecutionResult.Succeeded(new byte[finalLength], []),
        };
    }

    private static ExecutedRunRule WithScript(ExecutedRunRule executed, UserScriptPhase phase, int beforeLength,
        int afterLength, ImmutableArray<string> changedSlots, ImmutableArray<UserScriptWarning> warnings)
    {
        using JsonDocument parameters = JsonDocument.Parse("{}");
        UserScriptIdentity identity = new("script.py", new string('a', 64));
        UserScriptSequenceStep step = new(identity, UserScriptLanguage.Python, parameters.RootElement,
            inputSlot: phase == UserScriptPhase.Pre ? "source" : null);
        UserScriptExecutionAudit execution = new(identity, phase, 0, parameters.RootElement,
            new ExternalProcessInvocation("interpreter", "staging", []), null, 0, TimeSpan.Zero, "", new string('a', 64), new string('b', 64));
        UserScriptOutcome outcome = UserScriptOutcome.FromAudit(new byte[afterLength],
            new UserScriptMutationAudit(beforeLength, [], [], changedSlots), execution, warnings, []);
        UserScriptSequenceAudit audit = new(step, phase, 0, UserScriptSequenceDisposition.Ran, outcome);
        return executed with { UserScripts = new RuleRunScriptAudit([audit]) };
    }
}
