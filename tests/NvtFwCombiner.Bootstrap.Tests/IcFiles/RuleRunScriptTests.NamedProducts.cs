// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>The shipped Customized Merge example runs through RuleRun and the real staged interpreter.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Named immutable input reads and the full output view produce exactly the declared synthetic write.</summary>
    [Fact]
    public async Task CustomizedMergeExampleReadsNamedInputAndWritesOnlyDeclaredBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        RuleFixture fixture = await NamedProductExampleAsync(workspace);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal([0x33, 0x22, 0x11, .. new byte[29]],
            await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Equal([0x11, 0x22, 0x33], await ReadBytesAsync(workspace.PathFor("input.bin"), TestContext.Current.CancellationToken));
        UserScriptSequenceAudit audit = Assert.Single(Assert.IsType<RuleRunScriptAudit>(result.Report.UserScripts).Steps,
            step => step.Script == fixture.Global);
        Assert.Equal(UserScriptPhase.Global, audit.Phase);
        Assert.Equal(UserScriptSequenceDisposition.Ran, audit.Disposition);
        Assert.Equal(0, audit.ExitCode);
        Assert.StartsWith("Python ", audit.InterpreterVersion, StringComparison.Ordinal);
        Assert.Equal(new UserScriptRange("work", 0, 3), Assert.Single(audit.ChangedRanges));
        Assert.Empty(audit.OutsideWriteRanges);
        Assert.Empty(audit.ChangedInputSlots);
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    /// <summary>Unknown slots and regions fail in Python; undeclared writes fail in the host, with no publication.</summary>
    [Theory]
    [InlineData("other", "flash", "flashcode", 3, UserScriptFailureReason.NonZeroExit, "KeyError: 'source'")]
    [InlineData("source", "other", "flashcode", 3, UserScriptFailureReason.NonZeroExit, "KeyError: 'flash'")]
    [InlineData("source", "flash", "other", 3, UserScriptFailureReason.NonZeroExit, "KeyError: 'other'")]
    [InlineData("source", "flash", "flashcode", 1, UserScriptFailureReason.OutputMutationNotAllowed, "")]
    public async Task CustomizedMergeExampleRefusesUnknownNamesAndUndeclaredWrites(
        string slot, string regionName, string outputName, int writableLength, UserScriptFailureReason reason, string error)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(regionName);
        ArgumentNullException.ThrowIfNull(outputName);
        ArgumentNullException.ThrowIfNull(error);
        using TempWorkspace workspace = TempWorkspace.Create();
        RuleFixture fixture = await NamedProductExampleAsync(workspace, slot, regionName, writableLength, outputName);
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.script.script-failed", result.Code);
        UserScriptSequenceAudit audit = Assert.Single(Assert.IsType<RuleRunScriptAudit>(result.UserScripts).Steps,
            step => step.Script == fixture.Global);
        Assert.Equal(UserScriptSequenceDisposition.Failed, audit.Disposition);
        Assert.Equal(reason, audit.FailureReason);
        Assert.Contains(error, audit.StandardErrorTail, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
        Assert.Empty(Directory.EnumerateDirectories(workspace.PathFor("staging")));
    }

    private static async Task<RuleFixture> NamedProductExampleAsync(TempWorkspace workspace,
        string slot = "source", string regionName = "flash", int writableLength = 3, string outputName = "flashcode")
    {
        IcRuleCatalog catalog = RuleCatalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        IcLayout layout = ic.Layouts["flash"];
        IcInput input = layout.Inputs["source"] with { Id = slot, Kind = "source" };
        IcRegion region = layout.Regions["flash"] with { Id = regionName };
        layout = layout with
        {
            Inputs = layout.Inputs.Remove("source").Add(slot, input),
            Regions = layout.Regions.Remove("flash").Add(regionName, region),
        };
        IcRule rule = catalog.Rules["synthetic-base"];
        IcRulePlan plan = rule.Plans["merge"] with { Kind = ExperienceIds.GeneralMerge, UsesInputs = [slot] };
        catalog = catalog with
        {
            Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }),
            Rules = catalog.Rules.SetItem(rule.Id, rule with { Plans = rule.Plans.SetItem(plan.Id, plan) }),
        };
        string python = Assert.IsType<string>(UserScriptInterpreterResolver.FindExecutable(
            OperatingSystem.IsWindows() ? "python.exe" : "python3"));
        string examplePath = RepositoryPaths.FromRepositoryRoot("docs", "user-scripts", "customized-merge.py");
        if (outputName != "flashcode")
        {
            string example = Encoding.UTF8.GetString(await ReadBytesAsync(examplePath, TestContext.Current.CancellationToken));
            examplePath = workspace.Write("unknown-output.py", Encoding.UTF8.GetBytes(example.Replace(
                "output(\"flashcode\")", "output(\"" + outputName + "\")", StringComparison.Ordinal)));
        }
        RuleFixture fixture = await RuleAsync(workspace, new SystemExternalProcessRunner(), localScripts: false,
            supplied: catalog, findExecutable: _ => python,
            globalScriptPath: examplePath);
        _ = workspace.Write("input.bin", [0x11, 0x22, 0x33]);
        SourceMark mark = new(1, 1);
        SavedRuleStep.BuiltIn mapping = new(new IcStep(IcStepKind.Fill, "allow-script-write", new IcWhen([]), OverlapPolicy.Reject, mark)
        {
            To = new IcEndpoint.Region("output-image", regionName, 0, writableLength, mark),
            Fill = 0,
        });
        WriteRule(workspace, fixture.Document with
        {
            Inputs = [new SavedRuleInput(slot, "input.bin")],
            Steps = [mapping],
        });
        return fixture;
    }
}
