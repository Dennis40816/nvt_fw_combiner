// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;

namespace NvtFwCombiner.Application.Tests;

/// <summary>New script notices extend the existing exhaustive classifier contract.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    /// <summary>A host-observed input-copy edit is a warning, with the ignored slot preserved.</summary>
    [Fact]
    public void ScriptInputCopyNoticeRetainsItsSlot()
    {
        UserRuleCheckResult result = UserRuleCheckClassifier.Classify(ScriptCopyNotice());

        Assert.True(result.CanProduceOutput);
        CompositionIssueReference issue = Assert.Single(result.Warnings);
        Assert.Equal("source", Assert.Single(issue.Locations).SlotId);
        Assert.Equal("user-rule.script.input-copy-changed", issue.Cause.Code);
    }

    /// <summary>A script-authored warning retains the actual message in the canonical issue channel.</summary>
    [Fact]
    public void ScriptWarningRetainsOriginalMessage()
    {
        UserRuleCheckResult result = UserRuleCheckClassifier.Classify(ScriptWarningNotice());

        Assert.True(result.CanProduceOutput);
        Assert.Equal("Inspect this result.", Detail(Assert.Single(result.Warnings)).Issue.Message);
    }

    /// <summary>Default collections and unresolved locations in the added notice facts fail closed.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void MalformedScriptNoticeFactsAreRejected(int kind)
    {
        UserRuleScriptOutcome original = new(UserRuleScriptStatus.Succeeded, 0, 16, 16, []);
        UserRuleScriptOutcome invalid = kind switch
        {
            0 => original with { ChangedInputSlots = default },
            1 => original with { ChangedInputSlots = [" "] },
            2 => original with { Warnings = default },
            3 => original with { Warnings = [new UserRuleScriptWarning(" ")] },
            4 => original with { HostOutsideWrites = System.Collections.Immutable.ImmutableArray.Create(Range("unknown", 0, 1)) },
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        UserRuleCheckResult result = UserRuleCheckClassifier.Classify(Request([new UserRuleStepFacts("script") { Script = invalid }]));

        Assert.False(result.CanProduceOutput);
        Assert.Equal("user-rule.facts.invalid", Assert.Single(result.Failures).Cause.Code);
    }

    /// <summary>A region-only script annotation retains its identity without inventing an address range.</summary>
    [Fact]
    public void ScriptWarningRetainsRegionWithoutInventingRange()
    {
        UserRuleCheckRequest request = Request([new UserRuleStepFacts("script")
        {
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, [])
            {
                Warnings = [new UserRuleScriptWarning("Inspect this region.", RegionId: "named")],
            },
        }]) with
        {
            Layout = Layout() with
            {
                Regions = [new UserRuleRegion("named", Range("flash", 0, 4), NvtFwCombiner.Domain.Composition.RegionAccessKind.Whole)],
            },
        };

        UserRuleCheckResult result = UserRuleCheckClassifier.Classify(request);

        CompositionIssueLocation location = Assert.Single(Assert.Single(result.Warnings).Locations);
        Assert.Equal("named", location.RegionId);
        Assert.Null(location.SourceRange);
        Assert.Null(location.OutputRange);
    }

    private static UserRuleCheckRequest ScriptCopyNotice()
    {
        return Request([new UserRuleStepFacts("script")
        {
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, []) { ChangedInputSlots = ["source"] },
        }]);
    }

    private static UserRuleCheckRequest ScriptWarningNotice()
    {
        return Request([new UserRuleStepFacts("script")
        {
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, [])
            {
                Warnings = [new UserRuleScriptWarning("Inspect this result.")],
            },
        }]);
    }
}
