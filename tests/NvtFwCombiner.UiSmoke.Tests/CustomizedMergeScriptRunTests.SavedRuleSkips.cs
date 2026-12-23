using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CustomizedMergeScriptRunTests
{
    /// <summary>Save stores what the last Build skipped, and opening the rule unchecks that script again.</summary>
    [AvaloniaFact]
    public async Task SavedRuleRestoresTheSkippedScript()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-skip");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptRows[0].IsRun = false;
        shell.OutputDelivery.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);

        string rule = workspace.PathFor("skips.json");
        Assert.True(await shell.Merge.SaveRuleAsAsync(rule));
        Assert.Equal(["example.ps1"], SkippedNames(rule));
        await OpenAndBindAsync(shell, workspace, rule);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        Assert.False(shell.OutputDelivery.ScriptRows[0].IsRun);
        Assert.True(shell.OutputDelivery.ScriptRows[1].IsRun);
        Assert.False(shell.OutputDelivery.ScriptsConsented);
    }

    /// <summary>A cancelled Build is not a choice to store, and without a rule the file has no new field.</summary>
    [AvaloniaFact]
    public async Task CancelledBuildStoresNoSkip()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-cancel");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptRows[0].IsRun = false;
        shell.OutputDelivery.CancelCommand.Execute(null);

        string rule = workspace.PathFor("skips.json");
        Assert.True(await shell.Merge.SaveRuleAsAsync(rule));

        Assert.DoesNotContain("skippedGlobalScripts", await File.ReadAllTextAsync(rule, TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Save keeps the stored entries until a Build chooses. A changed script is listed checked and replaces its
    /// old entry; a script this computer does not have stays.
    /// </summary>
    [AvaloniaFact]
    public async Task BuildReplacesOnlyTheSkipsOfListedScripts()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-changed");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace);
        string stale = new('0', 64);
        string rule = workspace.Write("skips.json", Encoding.UTF8.GetBytes($$"""
            {"schemaVersion":"3.0","name":"skips","ic":"NT51926","mode":"{{ExperienceIds.GeneralMerge}}",
             "output":{"size":"0x00008","fill":"0xFF"},
             "copies":[{"from":"source","at":"0x00000","to":"0x00004","length":"0x00004"}],"scripts":[],
             "skippedGlobalScripts":[{"name":"elsewhere.ps1","sha256":"{{stale}}"},{"name":"example.ps1","sha256":"{{stale}}"}]}
            """));
        await OpenAndBindAsync(shell, workspace, rule);

        Assert.True(await shell.Merge.SaveRuleAsync());
        Assert.Equal(["elsewhere.ps1", "example.ps1"], SkippedNames(rule));

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(Assert.Single(shell.OutputDelivery.ScriptRows).IsRun);
        shell.OutputDelivery.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(await shell.Merge.SaveRuleAsync());

        Assert.Equal(["elsewhere.ps1"], SkippedNames(rule));
    }

    /// <summary>A choice made without a rule does not follow to another IC or to a new set of sources.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SkipDoesNotFollowToANewLayout(bool changeIc)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-new-layout");
        (MainWindowViewModel shell, _) = await CreateAsync(workspace, scriptCount: 2);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.OutputDelivery.ScriptRows[0].IsRun = false;
        shell.OutputDelivery.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);

        if (changeIc) { shell.WorkflowSession.SelectedIc = "NT51929"; }
        else { shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge); }
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        (mapping.SourceStartAddress, mapping.TargetStartAddress, mapping.Length) = ("0", "4", "4");
        shell.Merge.GeneralMergeOutputLength = "8";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.PathFor("source.bin"), TestContext.Current.CancellationToken);
        string rule = workspace.PathFor("next.json");
        Assert.True(await shell.Merge.SaveRuleAsAsync(rule), shell.Merge.Issues.RuleIssueMessage);

        Assert.DoesNotContain("skippedGlobalScripts", await File.ReadAllTextAsync(rule, TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    private static async Task OpenAndBindAsync(MainWindowViewModel shell, TempWorkspace workspace, string rule)
    {
        Assert.True(await shell.Merge.OpenRuleAsync(rule));
        await shell.WorkflowSession.SetSlotFileAsync(Assert.Single(shell.Merge.GeneralMergeMappings).MappingId,
            workspace.PathFor("source.bin"), TestContext.Current.CancellationToken);
    }

    private static string[] SkippedNames(string rule)
    {
        return [.. JsonNode.Parse(File.ReadAllText(rule))!["skippedGlobalScripts"]!.AsArray()
            .Select(script => script!["name"]!.GetValue<string>())];
    }
}
