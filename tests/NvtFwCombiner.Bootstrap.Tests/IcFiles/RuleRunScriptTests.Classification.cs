// Copyright (c) 2026. All rights reserved.

using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Production RuleRun uses canonical map facts and the single check classifier.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Operation carrier regions have no access policy and do not enter the script protocol.</summary>
    [Fact]
    public async Task RuleRunFiltersOperationRegionWithoutAccess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonElement protocol = default;
        ScriptRunner runner = new(async (command, token) =>
        {
            using JsonDocument document = JsonDocument.Parse(await ReadBytesAsync(Path.Combine(command.WorkingDirectory, "request.json"), token));
            protocol = document.RootElement.Clone();
        });
        IcRuleCatalog catalog = ChangeRuleLayout(static layout => layout with
        {
            Regions = layout.Regions.Add("operation-carrier", layout.Regions["flash"] with
            {
                Id = "operation-carrier",
                Origin = "operation",
                Access = null,
            }),
        });
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();

        _ = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("flash", Assert.Single(protocol.GetProperty("regions").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(2, runner.Commands.Count);
    }

    /// <summary>A post script changing CRC-covered bytes inside the declared allowance warns through CheckWritePolicy.</summary>
    [Fact]
    public async Task RuleRunPostWriteInsideAllowanceGetsIntegrityClassification()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        IcRuleCatalog catalog = ChangeRuleLayout(static layout => layout with
        {
            Integrity = [new IcIntegrity("covered", null, "crc", null,
                [new IcAddressedRange("output-image", new ByteRange(0, 1))], [])],
        });
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false, supplied: catalog);
        WriteRule(workspace, fixture.Document with { Post = [RuleScript(fixture.Post, "post")] });
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Contains(result.Report.CheckEvidence, static issue => issue.Cause.Code == "user-rule.integrity.not-recalculated" &&
            issue.Cause.SubjectId == "script-0" && issue.Cause.Variant == "covered");
        Assert.DoesNotContain(result.Report.Checks, static issue => issue.Code == "user-rule.script.outside-declared-range");
        Assert.Equal([2, .. new byte[31]], await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
    }

    /// <summary>A hidden-region script write gets the same typed access finding as a mapping write.</summary>
    [Fact]
    public async Task RuleRunHiddenRegionScriptWriteGetsRestrictedClassification()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        IcRuleCatalog catalog = ChangeRuleLayout(static layout => layout with
        {
            Regions = layout.Regions.SetItem("flash", layout.Regions["flash"] with { Access = "hidden" }),
        });
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, supplied: catalog);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Contains(result.Report.CheckEvidence, static issue => issue.Cause.Code == "user-rule.region.restricted-write" &&
            issue.Cause.SubjectId == "script-0" && issue.Cause.Variant == "flash");
        Assert.Contains(result.Report.CheckEvidence, static issue => issue.Cause.Code == "user-rule.region.restricted-write" &&
            issue.Cause.SubjectId == "mapping");
    }

    /// <summary>An unsupported calculator is refused before even an interpreter probe starts.</summary>
    [Fact]
    public async Task RuleRunUnsupportedIntegrityStartsNoProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, supplied: UnsupportedCheckCatalog());
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.saved.integrity-algorithm-unsupported", result.Code);
        Assert.Equal("unsupported", result.Subject);
        Assert.Empty(runner.Commands);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }

    /// <summary>All-skipped scripts use the same integrity behavior and bytes as a rule without scripts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RuleRunWithoutApplicableScriptsKeepsNoScriptCheckBehavior(bool skippedGlobals)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false,
            globalScripts: skippedGlobals, supplied: UnsupportedCheckCatalog());
        WriteRule(workspace, fixture.Document with
        {
            SkippedGlobalScripts = skippedGlobals
                ? [new SavedRuleSkippedScript(fixture.Global.Name, fixture.Global.Sha256),
                    new SavedRuleSkippedScript(fixture.Skipped.Name, fixture.Skipped.Sha256)] : [],
        });
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Empty(result.Report.Checks);
        Assert.Empty(runner.Commands);
        Assert.Equal([1, .. new byte[31]], await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.False(result.Report.UserScripts?.ProcessedByUserScript ?? false);
        Assert.Equal(skippedGlobals ? 2 : 0, result.Report.UserScripts?.Steps.Length ?? 0);
        Assert.All(result.Report.UserScripts?.Steps ?? [],
            static step => Assert.Equal(UserScriptSequenceDisposition.SkippedByRule, step.Disposition));
    }

    /// <summary>A user mapping name cannot collide with an audit step when both enter canonical admission.</summary>
    [Fact]
    public async Task RuleRunScriptAuditIdentityDoesNotCollideWithMappingName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(IncrementWorkAsync);
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false);
        SavedRuleStep.BuiltIn mapping = MappingStep();
        WriteRule(workspace, fixture.Document with
        {
            Steps = [mapping with { Declaration = mapping.Declaration with { Id = "script-0" } }],
            Post = [RuleScript(fixture.Post, "post")],
        });
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.DoesNotContain(result.Report.Checks, static issue => issue.Code == "user-rule.facts.invalid");
        Assert.Equal(2, runner.Commands.Count);
    }

    private static IcRuleCatalog UnsupportedCheckCatalog()
    {
        return ChangeRuleLayout(static layout => layout with
        {
            Checks = [new IcCheck("unsupported", new IcAddressedRange("output-image", new ByteRange(28, 4)),
                [new IcAddressedRange("output-image", new ByteRange(0, 28))], false, "unknown", null)],
        });
    }

    private static IcRuleCatalog ChangeRuleLayout(Func<IcLayout, IcLayout> change)
    {
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcFacts changed = ic with { Layouts = ic.Layouts.SetItem("flash", change(ic.Layouts["flash"])) };
        return catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, changed) };
    }

    private static void WriteRule(TempWorkspace workspace, SavedRuleDocument document)
    {
        _ = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Assert.IsType<string>(SavedRuleWriter.Write(document, SavedRuleScope.UserRule).Value)));
    }
}
