// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.IcFiles.RuleRunSavedRuleTests;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Canonical warning evidence in the rule report.</summary>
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

    /// <summary>Each classified occurrence retains its code, text and captured locations in the report.</summary>
    [Theory]
    [MemberData(nameof(WarningCases))]
    public async Task EveryWarningReachesReport(string kind, string code)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        RuleRunApplicationStages stages = Stages(Adapter(Catalog(), workspace), workspace);
        RuleRunContext context = new(new RuleRunRequest(new RuleReference.SavedFile("rule.yaml"), [], []),
            new AuthoringRevision(1), DateTimeOffset.UnixEpoch);
        UserRuleCheckResult classified = UserRuleCheckClassifier.Classify(WarningRequest(kind));
        CompositionIssueReference reference = Assert.Single(classified.Warnings);
        CompositionIssue issue = Assert.IsType<CompositionIssueUserRuleDetail>(reference.Detail).Issue;
        CheckedRunRule checks = new(Executed(), [issue]) { CheckEvidence = [reference] };

        RuleRunStageResult<ReportedRunRule> result = await stages.ReportAsync(context, new NamedRunRule(checks, "image.bin"),
            TestContext.Current.CancellationToken);

        Assert.True(classified.CanProduceOutput);
        Assert.Empty(classified.Failures);
        RuleRunReport report = Assert.IsType<ReportedRunRule>(result.Value).Report;
        CompositionIssue warning = Assert.Single(report.Checks);
        Assert.Equal(code, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        Assert.Equal(issue.Message, warning.Message);
        CompositionIssueReference evidence = Assert.Single(report.CheckEvidence);
        Assert.Equal(kind, Assert.IsType<CompositionIssueUserRuleDetail>(evidence.Detail).Kind.ToString());
        Assert.Equal(code, evidence.Cause.Code);
        Assert.Equal(reference.Locations, evidence.Locations);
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

    private static ExecutedRunRule Executed()
    {
        const int capacity = 16;
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", capacity, 0),
            [new AddressSpace("output-image", capacity, AddressSpaceMutability.Mutable)], []);
        BoundRunRule bound = new(new SourceRunRule(new RuleRunDeclaration("rule", new Handle(), true, null, [])),
            ImmutableDictionary<string, RuleRunInput>.Empty.Add("source", new RuleRunInput("source.bin", [1, 2, 3, 4, 5, 6, 7, 8],
                new FileStamp(8, new string('a', 64)))));
        RuleRunPreparation preparation = new(new Handle(), "SYNTHETIC-IC", "general-merge", "binding", "layout", null,
            new RuleRunNaming("naming", "image.bin", false, []), [], null, false, null);
        CompiledRunRule compiled = new(new AdmittedRunRule(bound, new RuleRunAdmissionState(preparation, null, null), []), plan, "fingerprint");
        return new ExecutedRunRule(compiled, CompositionExecutionResult.Succeeded(new byte[capacity], []));
    }

    private sealed record Handle : RuleRunHandle;
}
