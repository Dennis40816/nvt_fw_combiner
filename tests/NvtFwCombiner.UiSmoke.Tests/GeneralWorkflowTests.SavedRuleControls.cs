using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    /// <summary>Rule interaction failures retain the action and available path across language changes.</summary>
    [Theory]
    [InlineData("Open", "RuleActionOpenFailed", "RuleActionOpenUnavailable")]
    [InlineData("Save", "RuleActionSaveFailed", "RuleActionSaveUnavailable")]
    [InlineData("SaveAs", "RuleActionSaveAsFailed", "RuleActionSaveAsUnavailable")]
    public void RuleActionFailureRetainsActionAndOptionalFile(string action, string withPath, string withoutPath)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        string?[] paths = ["rules/layout.json", null];
        string[] languages = ["English", "Traditional Chinese"];
        foreach (string? path in paths)
        {
            shell.Merge.Issues.SetRuleActionFailure(Enum.Parse<RuleFileAction>(action), path);
            foreach (string language in languages)
            {
                shell.SelectedLanguage = language;
                string message = shell.Merge.Issues.RuleIssueMessage;
                Assert.Equal(shell.Text.Format(path is null ? withoutPath : withPath, Path.GetFileName(path)), message);
                Assert.Equal("saved-rule.action.failed" + (path is null ? "" : Environment.NewLine + path),
                    shell.Merge.Issues.RuleIssueTooltip);
                Assert.Equal(path is null ? 2 : 3, message.Split('\n').Length);
                string headline = message.Split('\n')[0];
                Assert.Equal(action switch
                {
                    "Open" => language == "English" ? "The rule could not be opened." : "無法開啟規則",
                    "Save" => language == "English" ? "The rule could not be saved." : "無法儲存規則",
                    _ => language == "English" ? "The rule could not be saved as a new file." : "無法將規則另存新檔。",
                }, headline);
                Assert.Contains(shell.Text.Get(action switch
                {
                    "Open" => "OpenRule",
                    "Save" => "SaveRule",
                    _ => "HexEditorSaveAsLabel",
                }), message.Split('\n')[^1], StringComparison.Ordinal);
                Assert.DoesNotContain(language == "English" ? "." : "。", headline, StringComparison.Ordinal);
                Assert.Equal("saved-rule.action.failed", shell.Merge.Issues.RuleIssueCode);
                Assert.DoesNotContain("saved-rule", message, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>A picker failure before a file is chosen names the Open action without a file.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RulePickerFailureUsesLocalizedFallback(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeSources card = RuleCard(host);
        card.PickOpenRuleAsync = static (_, _) => Task.FromException<string?>(new IOException("raw picker failure"));
        card.FindControl<Button>("OpenRuleButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(host.Shell.Text.GetRuleActionFailure(RuleFileAction.Open, null), host.Shell.Merge.Issues.RuleIssueMessage);
        Assert.DoesNotContain("raw picker failure", host.Shell.Merge.Issues.RuleIssueMessage, StringComparison.Ordinal);
    }

    private static GeneralMergeSources RuleCard(MergeOutputLayoutTestHost host)
    {
        host.Render();
        return Assert.Single(host.Window.GetVisualDescendants().OfType<GeneralMergeSources>(),
            static card => card.IsEffectivelyVisible);
    }

    private static string WriteRule(TempWorkspace workspace, string name = "Two copies")
    {
        string json = RuleJson.Replace("NT51926", "NT51929", StringComparison.Ordinal)
            .Replace("left", "tp", StringComparison.Ordinal).Replace("right", "dp", StringComparison.Ordinal)
            .Replace("Two copies", name, StringComparison.Ordinal);
        return workspace.Write("layout.json", Encoding.UTF8.GetBytes(json));
    }

    private static Task NextRulePublicationAsync(MergePresentationViewModel merge)
    {
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        merge.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(merge.CurrentRuleName)) { _ = published.TrySetResult(); }
        };
        return published.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    /// <summary>Both languages keep the actions visible beside a long rule name at narrow widths.</summary>
    [AvaloniaTheory]
    [InlineData(940, false)]
    [InlineData(940, true)]
    [InlineData(960, false)]
    [InlineData(960, true)]
    [InlineData(1000, false)]
    [InlineData(1000, true)]
    public async Task RuleHeaderOpensImmediatelyAndFitsTheInputCard(int width, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        host.Window.Width = width;
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeSources card = RuleCard(host);
        Button open = card.FindControl<Button>("OpenRuleButton")!;
        Button save = card.FindControl<Button>("SaveRuleButton")!;
        TextBlock name = card.FindControl<TextBlock>("RuleName")!;
        TextBlock title = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Text == host.Shell.Text.InputFilesTitle);
        Assert.False(name.IsVisible);
        Assert.False(save.IsEnabled);
        Assert.True(ToolTip.GetShowOnDisabled(save));
        Assert.Equal(host.Shell.Text.Get("RuleRangesRequired"), ToolTip.GetTip(save));
        Assert.Equal(chinese ? "開啟規則" : "Open rule", open.Content);
        Assert.Equal(chinese ? "儲存規則" : "Save rule", save.Content);
        string fullName = new('M', 60);
        string path = WriteRule(workspace, fullName);
        int calls = 0;
        card.PickOpenRuleAsync = (_, _) =>
        {
            calls++;
            return Task.FromResult<string?>(path);
        };
        Task opened = NextRulePublicationAsync(host.Shell.Merge);
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, calls);
        await opened;
        host.Render();
        Assert.True(name.IsEffectivelyVisible);
        Assert.Equal(fullName, name.Text);
        Assert.Equal(fullName, ToolTip.GetTip(name));
        Assert.True(save.IsEnabled);
        Assert.True(host.Bounds(title).Right <= host.Bounds(name).Left);
        Assert.True(name.Bounds.Width > 0 && host.Bounds(name).Right <= host.Bounds(open).Left);
        Assert.True(host.Bounds(open).Right <= host.Bounds(save).Left);
        Assert.True(host.Bounds(save).Right <= host.Bounds(card).Right);
        Assert.Equal(host.Bounds(title).Top, host.Bounds(open).Top, precision: 1);
    }

    /// <summary>Replacing a loaded source requires confirmation before the picker can run.</summary>
    [AvaloniaFact]
    public async Task RuleConfirmationAndCancelledPickerLeaveTheSourceAlone()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeSources card = RuleCard(host);
        Button open = card.FindControl<Button>("OpenRuleButton")!;
        Flyout confirm = Assert.IsType<Flyout>(FlyoutBase.GetAttachedFlyout(open));
        GeneralMergeMappingViewModel row = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        int calls = 0;
        card.PickOpenRuleAsync = (_, _) =>
        {
            calls++;
            return Task.FromResult<string?>(null);
        };
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        Assert.True(confirm.IsOpen);
        Assert.Equal(0, calls);
        StackPanel content = Assert.IsType<StackPanel>(confirm.Content);
        Button[] actions = [.. content.GetVisualDescendants().OfType<Button>()];
        Assert.Equal(["Cancel", "Open rule"], actions.Select(button => button.Content as string));
        Assert.True(actions[0].Focus());
        host.Press(PhysicalKey.Escape);
        Assert.False(confirm.IsOpen);
        Assert.Equal(0, calls);
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        actions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(confirm.IsOpen);
        Assert.Equal(0, calls);
        Assert.Same(row, Assert.Single(host.Shell.Merge.GeneralMergeMappings));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        actions[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(confirm.IsOpen);
        Assert.Equal(1, calls);
        Assert.Same(row, Assert.Single(host.Shell.Merge.GeneralMergeMappings));
        Assert.True(row.HasFile);
    }

    /// <summary>A 1 MiB default output pads the empty row to six digits, which is not an edit.</summary>
    [AvaloniaFact]
    public async Task RuleOpensWithoutAskingOnAnUntouchedPageWithSixDigitAddresses()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeSources card = RuleCard(host);
        GeneralMergeMappingViewModel row = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        Assert.Equal("0x000000", row.TargetStartAddress);
        int calls = 0;
        card.PickOpenRuleAsync = (_, _) =>
        {
            calls++;
            return Task.FromResult<string?>(null);
        };
        card.FindControl<Button>("OpenRuleButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, calls);
    }

    /// <summary>Save prompts on the first save and writes directly after opening a named rule.</summary>
    [AvaloniaFact]
    public async Task RuleMenuUsesTheCurrentPathOnlyForSave()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, writableFile: FirmwarePathDisplay.Normalize(workspace.PathFor("layout.json")));
        await host.LoadGeneralAsync(workspace);
        GeneralMergeSources card = RuleCard(host);
        Button save = card.FindControl<Button>("SaveRuleButton")!;
        MenuFlyout menu = Assert.IsType<MenuFlyout>(save.Flyout);
        List<string> suggestions = [];
        card.PickSaveRuleAsync = (_, _, suggestion) =>
        {
            suggestions.Add(suggestion);
            return Task.FromResult<string?>(null);
        };
        Assert.True(save.Focus());
        host.Press(PhysicalKey.Enter);
        Assert.True(menu.IsOpen);
        MenuItem[] items = [.. menu.Items.Cast<MenuItem>()];
        Assert.Equal(["Save", "Save as…"], items.Select(item => item.Header as string));
        items[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();
        Assert.Equal(["NT51929-rule.json"], suggestions);
        Assert.Null(host.Shell.Merge.CurrentRuleName);
        string path = WriteRule(workspace);
        MergePresentationViewModel merge = host.Shell.Merge;
        Assert.True(await merge.OpenRuleAsync(path));
        merge.GeneralMergeOutputFillByte = "0x42";
        menu.ShowAt(save);
        items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();
        Assert.Equal(["NT51929-rule.json", "Two copies.json"], suggestions);
        Assert.True(merge.CanSaveRule);
        Task saved = NextRulePublicationAsync(merge);
        menu.ShowAt(save);
        items[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        DateTime deadline = DateTime.UtcNow.AddSeconds(8);
        while (!saved.IsCompleted && !merge.Issues.HasRuleIssue && suggestions.Count == 2 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        Assert.Equal(2, suggestions.Count);
        Assert.True(merge.Issues.RuleIssueCode is null, merge.Issues.RuleIssueMessage);
        await saved;
        menu.Hide();
        Assert.Equal(2, suggestions.Count);
        Assert.Contains("0x42", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken),
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A storage-provider failure uses the localized action message and retains the code for the tooltip.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RulePickerFailureShowsPlainLocalizedMessage(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeSources card = RuleCard(host);
        card.PickOpenRuleAsync = (_, _) => throw new IOException("Storage provider unavailable");

        card.FindControl<Button>("OpenRuleButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();

        Assert.Equal(host.Shell.Text.GetRuleActionFailure(RuleFileAction.Open, null), host.Shell.Merge.Issues.RuleIssueMessage);
        Assert.Equal("saved-rule.action.failed", host.Shell.Merge.Issues.RuleIssueCode);
        TextBlock message = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == host.Shell.Merge.Issues.RuleIssueMessage);
        Assert.Equal("saved-rule.action.failed", ToolTip.GetTip(Assert.IsType<Control>(message.Parent, exactMatch: false)));
    }

    /// <summary>Refusal appears once, inside the source card.</summary>
    [AvaloniaFact]
    public async Task RuleRefusalIsSeparateFromOutputIssues()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeSources card = RuleCard(host);
        string path = workspace.Write("old.json", Encoding.UTF8.GetBytes("{\"schemaVersion\":\"2.0\"}"));
        Assert.False(await host.Shell.Merge.OpenRuleAsync(path));
        host.Render();
        TextBlock message = Assert.Single(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == host.Shell.Text.Format("RuleVersionTwo", "old.json"));
        Assert.Contains(card, message.GetVisualAncestors());
        Assert.Empty(host.Shell.Merge.Issues.GeneralMergeInitializerIssueMessage);
    }

    /// <summary>Pointer hover paints the outline and fill. Preview disables both actions until completion.</summary>
    [AvaloniaFact]
    public async Task RuleActionsShowHoverAndFollowRunState()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeSources card = RuleCard(host);
        Button open = card.FindControl<Button>("OpenRuleButton")!;
        Button save = card.FindControl<Button>("SaveRuleButton")!;
        host.Window.MouseMove(new(1, 1), RawInputModifiers.None);
        host.Render();
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(open.BorderBrush, exactMatch: false).Color.A);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(open.Background, exactMatch: false).Color.A);
        host.Window.MouseMove(host.Bounds(open).Center, RawInputModifiers.None);
        host.Render();
        Assert.True(Assert.IsType<ISolidColorBrush>(open.BorderBrush, exactMatch: false).Color.A > 0);
        Assert.True(Assert.IsType<ISolidColorBrush>(open.Background, exactMatch: false).Color.A > 0);
        bool disabled = false;
        host.Shell.RunSession.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(host.Shell.RunSession.IsRunInProgress) && host.Shell.RunSession.IsRunInProgress)
            {
                disabled = !open.IsEnabled && !save.IsEnabled;
            }
        };
        await host.Shell.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(disabled);
        Assert.True(open.IsEnabled && save.IsEnabled);
    }

    /// <summary>Captures the source card and its two flyouts in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedRuleControlCaptures(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, height: 1100, dark: dark);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeSources card = RuleCard(host);
        string theme = dark ? "dark" : "light";
        host.Capture($"saved-rule-rest-{theme}");
        Assert.True(await host.Shell.Merge.OpenRuleAsync(WriteRule(workspace)));
        host.Render();
        host.Capture($"saved-rule-opened-{theme}");
        Button save = card.FindControl<Button>("SaveRuleButton")!;
        Assert.True(save.Focus());
        host.Press(PhysicalKey.Enter);
        MenuFlyout menu = Assert.IsType<MenuFlyout>(save.Flyout);
        Assert.True(menu.IsOpen);
        host.Capture($"saved-rule-save-menu-{theme}");
        menu.Hide();
        Button open = card.FindControl<Button>("OpenRuleButton")!;
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        Flyout confirm = Assert.IsType<Flyout>(FlyoutBase.GetAttachedFlyout(open));
        Assert.True(confirm.IsOpen);
        host.Capture($"saved-rule-open-confirm-{theme}");
        confirm.Hide();
    }
}
