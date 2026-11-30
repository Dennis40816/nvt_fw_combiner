// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Canonical warning transport through the result and CLI output.</summary>
public sealed partial class RuleRunWarningDeliveryTests
{
    /// <summary>One behavioral witness per warning kind, with independent wire codes.</summary>
    public static TheoryData<string, string> WarningCases =>
    [
        new TheoryDataRow<string, string>("OverlappingWrites", "user-rule.write.overlap"),
        new TheoryDataRow<string, string>("RestrictedRegionWrite", "user-rule.region.restricted-write"),
        new TheoryDataRow<string, string>("OutputLengthNotDeclared", "user-rule.output.length-not-declared"),
        new TheoryDataRow<string, string>("IntegrityNotRecalculated", "user-rule.integrity.not-recalculated"),
        new TheoryDataRow<string, string>("ScriptWriteOutsideDeclaredRange", "user-rule.script.outside-declared-range"),
        new TheoryDataRow<string, string>("ScriptLengthChanged", "user-rule.script.length-changed"),
        new TheoryDataRow<string, string>("PaddingApplied", "user-rule.input.padding-applied"),
        new TheoryDataRow<string, string>("DpVersionUnreadable", "user-rule.naming.dp-version-unreadable"),
        new TheoryDataRow<string, string>("ScriptInputCopyChanged", "user-rule.script.input-copy-changed"),
        new TheoryDataRow<string, string>("ScriptWarning", "user-rule.script.warning"),
    ];

    /// <summary>The transport table must grow when the canonical owner adds another warning kind.</summary>
    [Fact]
    public void WarningTableCoversEveryCanonicalWarningKind()
    {
        int expected = Enum.GetValues<UserRuleCheckKind>().Count(static kind =>
            UserRuleCheckCodes.Describe(kind).Severity == CompositionIssueSeverity.Warning);

        Assert.Equal(expected, WarningCases.Count);
    }

    /// <summary>Each classified occurrence retains its code, text and captured locations in CLI output.</summary>
    [Theory]
    [MemberData(nameof(WarningCases))]
    public async Task EveryWarningReachesResultAndCli(string kind, string code)
    {
        UserRuleCheckResult classified = UserRuleCheckClassifier.Classify(WarningRequest(kind));
        CompositionIssueReference reference = Assert.Single(classified.Warnings);
        CompositionIssue issue = Assert.IsType<CompositionIssueUserRuleDetail>(reference.Detail).Issue;
        RuleRunReport report = new("rule", 1, "fingerprint", "image.bin", [issue], [], DateTimeOffset.UnixEpoch)
        {
            CheckEvidence = [reference],
        };
        RuleRunResult.Completed result = new(report, CompositionOutputCommitReceipt.CreateLoose("image.bin", "image.bin", [1]));
        using StringWriter stdout = new();

        int exitCode = await RunCliCommandHandler.RunAsync(["rule.yaml"], new ResultService(result), stdout, TestContext.Current.CancellationToken);

        Assert.True(classified.CanProduceOutput);
        Assert.Empty(classified.Failures);
        Assert.Equal(kind, Assert.IsType<CompositionIssueUserRuleDetail>(reference.Detail).Kind.ToString());
        Assert.Equal(code, Assert.Single(result.Report.Checks).Code);
        Assert.Equal(10, exitCode);
        using JsonDocument cli = JsonDocument.Parse(stdout.ToString());
        JsonElement cliIssue = Assert.Single(cli.RootElement.GetProperty("issues").EnumerateArray());
        Assert.Equal(code, cliIssue.GetProperty("code").GetString());
        Assert.Equal(issue.Message, cliIssue.GetProperty("message").GetString());
        JsonElement cliEvidence = Assert.Single(cli.RootElement.GetProperty("evidence").EnumerateArray());
        Assert.Equal(code, cliEvidence.GetProperty("code").GetString());
        AssertLocations(cliEvidence.GetProperty("locations"), reference.Locations);
    }

    /// <summary>Success without warnings keeps exit zero and the documented warning code remains distinct.</summary>
    [Fact]
    public async Task NoWarningExitCodeRemainsZero()
    {
        RuleRunReport report = new("rule", 1, "fingerprint", "image.bin", [], [], DateTimeOffset.UnixEpoch);
        RuleRunResult.Completed completed = new(report, CompositionOutputCommitReceipt.CreateLoose("image.bin", "image.bin", [1]));
        using StringWriter stdout = new();

        int code = await RunCliCommandHandler.RunAsync(["rule.yaml"], new ResultService(completed), stdout, TestContext.Current.CancellationToken);

        Assert.Equal(0, code);
        Assert.Contains("10 completed with warnings", RunCliCommandHandler.Usage, StringComparison.Ordinal);
    }

    private static void AssertLocations(JsonElement locations, IReadOnlyList<CompositionIssueLocation> expected)
    {
        JsonElement[] actual = [.. locations.EnumerateArray()];
        Assert.Equal(expected.Count, actual.Length);
        foreach ((JsonElement item, CompositionIssueLocation location) in actual.Zip(expected))
        {
            Assert.Equal(location.AddressSpaceId, item.GetProperty("addressSpaceId").GetString());
            Assert.Equal(location.SlotId, item.GetProperty("slotId").GetString());
            Assert.Equal(location.OperationId, item.GetProperty("operationId").GetString());
            Assert.Equal(location.RegionId, item.GetProperty("regionId").GetString());
            AssertRange(item.GetProperty("sourceRange"), location.SourceRange);
            AssertRange(item.GetProperty("outputRange"), location.OutputRange);
        }
    }

    private static void AssertRange(JsonElement actual, ByteRange? expected)
    {
        if (expected is { } range)
        {
            Assert.Equal(range.Start, actual.GetProperty("start").GetInt64());
            Assert.Equal(range.EndExclusive, actual.GetProperty("endExclusive").GetInt64());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, actual.ValueKind);
        }
    }

    private static UserRuleCheckRequest WarningRequest(string kind)
    {
        UserRuleResolvedLayout layout = new("output-image", 16, [16], [], []);
        UserRuleStepFacts write = new("write") { Writes = [Range("output-image", 0, 1)] };
        UserRuleStepFacts script = new("script")
        {
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, 16, 16, []),
        };
        UserRuleScriptOutcome outcome = Assert.IsType<UserRuleScriptOutcome>(script.Script);
        return kind switch
        {
            "OverlappingWrites" => new(layout, [write, write with { StepId = "later" }]),
            "RestrictedRegionWrite" => new(layout with
            {
                Regions = [new UserRuleRegion("reserved", Range("output-image", 0, 1), RegionAccessKind.Hidden)],
            }, [write]),
            "OutputLengthNotDeclared" => new(layout, [], RequestedOutputLength: 24),
            "IntegrityNotRecalculated" => new(layout with
            {
                Integrity = [new UserRuleIntegrity("checksum", UserRuleIntegrityKind.Checksum, [Range("output-image", 0, 1)])],
            }, [write]),
            "ScriptWriteOutsideDeclaredRange" => new(layout, [script with
            {
                Script = outcome with { ChangedRanges = [Range("output-image", 2, 1)] },
            }]),
            "ScriptLengthChanged" => new(layout, [script with { Script = outcome with { AfterLength = 17 } }]),
            "PaddingApplied" => new(layout, [new UserRuleStepFacts("read")
            {
                Reads = [new UserRuleRead("source", Range("source", 0, 16), 8, 0)],
            }]),
            "DpVersionUnreadable" => new(layout, [], DpVersion: UserRuleDpVersionStatus.Unreadable),
            "ScriptInputCopyChanged" => new(layout, [script with { Script = outcome with { ChangedInputSlots = ["source"] } }]),
            "ScriptWarning" => new(layout, [script with
            {
                Script = outcome with { Warnings = [new UserRuleScriptWarning("Inspect the output.")] },
            }]),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private static FirmwareAddressedRange Range(string space, long start, long length)
    {
        return new FirmwareAddressedRange(space, new ByteRange(start, length));
    }

    private static ExecutedRunRule Executed(string kind)
    {
        long capacity = kind == "OutputLengthNotDeclared" ? 24 : 16;
        int length = kind == "ScriptLengthChanged" ? 17 : checked((int)capacity);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", capacity, 0),
            [new AddressSpace("output-image", capacity, AddressSpaceMutability.Mutable)], []);
        BoundRunRule bound = new(new SourceRunRule(new RuleRunDeclaration("rule", new Handle(), true, null, [])),
            ImmutableDictionary<string, RuleRunInput>.Empty.Add("source", new RuleRunInput("source.bin", [1, 2, 3, 4, 5, 6, 7, 8],
                new FileStamp(8, new string('a', 64)))));
        RuleRunPreparation preparation = new(new Handle(), "SYNTHETIC-IC", "general-merge", "binding", "layout", null,
            new RuleRunNaming("naming", "image.bin", false, []), [], null, false, null);
        CompiledRunRule compiled = new(new AdmittedRunRule(bound, new RuleRunAdmissionState(preparation, null, null), []), plan, "fingerprint");
        return new ExecutedRunRule(compiled, CompositionExecutionResult.Succeeded(new byte[length], []));
    }

    private sealed record Handle : RuleRunHandle;

    private sealed class ResultService(RuleRunResult result) : IRuleRunService
    {
        public ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }
}
