using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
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

    /// <summary>The existing checkbox can skip a replacement while consent covers only the other script.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OrdinaryConsentCannotRunAReplacementScript(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-replacement");
        (MainWindowViewModel shell, CompositionHostServices host) = await CreateAsync(workspace, scriptCount: 2);
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        dialog.ScriptRows[0].IsRun = false;
        dialog.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("first.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        string rule = workspace.PathFor("layout.json");
        Assert.True(await shell.Merge.SaveRuleAsAsync(rule));

        CancellationToken token = TestContext.Current.CancellationToken;
        string source = await File.ReadAllTextAsync(workspace.PathFor("example.ps1"), token);
        UserScriptLibraryResult replacement = await host.UserScriptCatalog.ImportAsync("example.ps1",
            workspace.Write("replacement.ps1", Encoding.UTF8.GetBytes(source + "\n# revised\n")), token);
        UserScriptIdentity current = Assert.IsType<UserScriptIdentity>(replacement.Identity);
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(host);
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([new(current), snapshot.Globals[1]], snapshot.Revision), token));
        await OpenAndBindAsync(shell, workspace, rule);
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await using MergeOutputLayoutTestHost layout = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            width: 980, height: 640, chinese: chinese);
        ContentControl container = layout.Window.FindControl<ContentControl>("OutputDeliveryConfirmationModalHost")!;
        container.Content = dialog;
        container.IsVisible = true;
        layout.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(container.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        ScrollViewer details = modal.FindControl<ScrollViewer>("ScriptConsentDetails")!;
        Assert.True(details.IsEffectivelyVisible);
        Assert.Contains(chinese ? "指令碼：example.ps1" : "Script: example.ps1", dialog.ValidationMessage, StringComparison.Ordinal);
        CheckBox consent = modal.FindControl<CheckBox>("ScriptConsentToggle")!;
        consent.IsChecked = true;
        Assert.True(dialog.ScriptsConsented);
        Button confirm = modal.FindControl<Button>("ConfirmButton")!;
        Assert.False(confirm.IsEnabled);
        CheckBox changed = Assert.Single(details.GetVisualDescendants().OfType<CheckBox>(),
            toggle => toggle.DataContext is ScriptRunRow row && row.Identity == current);
        Assert.Null(changed.IsChecked);
        Assert.True(changed.TryFindResource("NfcWarningTextBrush", changed.ActualThemeVariant, out object? warningBrush));
        Assert.Same(warningBrush, changed.Foreground);
        string warning = dialog.ValidationMessage;
        OutputFillByteOptionsViewModel fill = dialog.FillByteOptions!;
        fill.BeginEdit();
        fill.CustomText = string.Empty;
        layout.Render();
        TextBlock inline = modal.FindControl<TextBlock>("FillByteValidation")!;
        TextBlock footer = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == warning);
        Assert.True(inline.IsEffectivelyVisible);
        Assert.Equal(dialog.Text.Format("OutputFillByteValidation", string.Empty), inline.Text);
        Assert.True(footer.IsEffectivelyVisible);
        Assert.False(confirm.IsEnabled);

        Assert.True(changed.Focus());
        layout.Press(PhysicalKey.Space);
        _ = Assert.NotNull(changed.IsChecked);
        Assert.NotSame(warningBrush, changed.Foreground);
        Assert.Equal(changed.IsChecked, Assert.IsType<ScriptRunRow>(changed.DataContext).IsRun);
        Assert.Equal(changed.IsChecked == true, dialog.AllowedScriptHashes.Contains(current.Sha256));
        Assert.False(consent.IsChecked);
        Assert.False(footer.IsEffectivelyVisible);
        Assert.True(inline.IsEffectivelyVisible);
        Assert.False(confirm.IsEnabled);
        if (changed.IsChecked == true)
        {
            layout.Press(PhysicalKey.Space);
        }
        Assert.False(changed.IsChecked);
        fill.CancelEdit();
        layout.Render();
        Assert.False(inline.IsEffectivelyVisible);
        Assert.False(footer.IsEffectivelyVisible);
        Assert.False(confirm.IsEnabled);
        consent.IsChecked = true;
        Assert.True(confirm.IsEnabled);
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.True(await shell.Merge.SaveRuleAsync());
        Assert.Equal(current.Sha256, JsonNode.Parse(await File.ReadAllTextAsync(rule, token))!["skippedGlobalScripts"]![0]!["sha256"]!.GetValue<string>());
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

    /// <summary>A saved skip survives a missing interpreter. Selecting the script blocks only that choice.</summary>
    [AvaloniaFact]
    public async Task SavedSkipAllowsBuildWithoutTheInterpreter()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-rule-missing");
        (MainWindowViewModel shell, CompositionHostServices host) = await CreateAsync(workspace);
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.Single(dialog.ScriptRows).IsRun = false;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("first.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        string rule = workspace.PathFor("skips.json");
        Assert.True(await shell.Merge.SaveRuleAsAsync(rule));
        UserScriptCatalogSnapshot snapshot = await SnapshotAsync(host);
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await host.UserScriptInterpreterSettings.SaveInterpreterSettingsAsync(
            new(new(null, workspace.PathFor("missing.exe")), snapshot.Revision), TestContext.Current.CancellationToken));
        await OpenAndBindAsync(shell, workspace, rule);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        Assert.True(dialog.IsOpen, shell.RunSession.LastRunResult.Detail);
        ScriptRunRow row = Assert.Single(dialog.ScriptRows);
        Assert.False(row.IsRun);
        Assert.True(dialog.CanConfirm);
        row.IsRun = true;
        dialog.ScriptsConsented = true;
        Assert.False(dialog.CanConfirm);
        string missingInterpreter = new ScriptTextResources(dialog.Text.Language).Failure(UserScriptStoreFailure.InterpreterNotFound);
        Assert.Equal(missingInterpreter, dialog.ValidationMessage);
        OutputFillByteOptionsViewModel fill = dialog.FillByteOptions!;
        fill.BeginEdit();
        fill.CustomText = string.Empty;
        Assert.True(fill.HasValidation);
        Assert.True(dialog.HasBlockingMessage);
        Assert.Equal(missingInterpreter, dialog.ValidationMessage);
        row.IsRun = false;
        Assert.False(dialog.HasBlockingMessage);
        Assert.False(dialog.CanConfirm);
        fill.CancelEdit();
        Assert.True(dialog.CanConfirm);
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        byte[] written = await File.ReadAllBytesAsync(workspace.PathFor("output.bin"), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], written);
    }

    /// <summary>Only an explicit Build choice replaces a changed skip. Unlisted names survive the save.</summary>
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
        OutputDeliveryConfirmationViewModel dialog = shell.OutputDelivery;
        Assert.True(dialog.AreScriptDetailsExpanded);
        Assert.Null(Assert.Single(dialog.ScriptRows).IsRun);
        Assert.Equal(dialog.Text.Get("ScriptChoiceRequired"), dialog.ScriptConsentSummary);
        Assert.Contains("example.ps1", dialog.ValidationMessage, StringComparison.Ordinal);
        dialog.ScriptsConsented = true;
        await dialog.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))));
        Assert.True(dialog.IsOpen);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        dialog.ScriptRows[0].IsRun = true;
        Assert.False(dialog.ScriptsConsented);
        Assert.True(Assert.Single(shell.OutputDelivery.ScriptRows).IsRun);
        shell.OutputDelivery.ScriptsConsented = true;
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(await shell.Merge.SaveRuleAsync());

        Assert.True(File.Exists(workspace.PathFor("ran")));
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
