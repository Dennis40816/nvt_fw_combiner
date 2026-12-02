using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.Behaviors;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises shared inline notices through the production window and keyboard.</summary>
public sealed class FirmwareMismatchNoticeTests
{
    /// <summary>Tab reaches both actions, leaves the notice, and Escape dismisses without accepting.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TabTraversesNoticeAndEscapeRestoresSafeFocus(bool numberMismatch)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-keyboard");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        Button background = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && ReferenceEquals(button.Command, shell.OpenSettingsCommand));
        Assert.True(background.Focus(NavigationMethod.Tab));
        OpenNotice(shell.WorkflowSession, numberMismatch);
        host.Render();

        // The old modal has no NoticeBar, hides the action rail and traps Tab in a cycle.
        NoticeBar notice = Assert.Single(host.Window.GetVisualDescendants().OfType<NoticeBar>());
        Assert.True(notice.IsEffectivelyVisible);
        Assert.True(shell.IsCompositionActionRailVisible);
        Button[] actions = [.. notice.GetVisualDescendants().OfType<Button>()];
        Assert.Equal(2, actions.Length);
        Assert.Same(numberMismatch ? shell.WorkflowSession.DismissFirmwareNumberMismatchCommand
            : shell.WorkflowSession.DismissFirmwareIcMismatchCommand, actions[0].Command);
        Assert.Same(numberMismatch ? shell.WorkflowSession.AcceptFirmwareNumberMismatchCommand
            : shell.WorkflowSession.AcceptFirmwareIcMismatchCommand, actions[1].Command);
        Assert.Same(actions[0], host.Window.FocusManager.GetFocusedElement());
        string ic = shell.WorkflowSession.SelectedIc;
        string number = shell.WorkflowSession.SelectedNumber;
        Press(host.Window, Key.Tab);
        Assert.Same(actions[1], host.Window.FocusManager.GetFocusedElement());
        Press(host.Window, Key.Tab);
        Assert.False(notice.IsKeyboardFocusWithin);
        Press(host.Window, Key.Tab, RawInputModifiers.Shift);
        Assert.Same(actions[1], host.Window.FocusManager.GetFocusedElement());
        Press(host.Window, Key.Tab, RawInputModifiers.Shift);
        Assert.Same(actions[0], host.Window.FocusManager.GetFocusedElement());
        Press(host.Window, Key.Tab, RawInputModifiers.Shift);
        Assert.False(notice.IsKeyboardFocusWithin);
        Press(host.Window, Key.Tab);
        Assert.Same(actions[0], host.Window.FocusManager.GetFocusedElement());
        Press(host.Window, Key.Escape);
        Assert.False(notice.IsEffectivelyVisible);
        Assert.Same(background, host.Window.FocusManager.GetFocusedElement());
        Assert.Equal(ic, shell.WorkflowSession.SelectedIc);
        Assert.Equal(number, shell.WorkflowSession.SelectedNumber);
    }

    /// <summary>Both prompt kinds reuse one retained shell and never block opening Settings.</summary>
    [AvaloniaFact]
    public async Task ReopeningEitherNoticeRetainsExactlyOneNonBlockingShell()
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-single-shell");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        // This ratchet fails for the former two modal shells and for two NoticeBar instances.
        NoticeBar retained = Assert.Single(host.Window.GetVisualDescendants().OfType<NoticeBar>());
        foreach (bool numberMismatch in new[] { false, true, false, true })
        {
            Button background = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && ReferenceEquals(button.Command, host.Shell.OpenSettingsCommand));
            Assert.True(background.Focus(NavigationMethod.Tab));
            OpenNotice(host.Shell.WorkflowSession, numberMismatch);
            host.Render();
            Assert.Same(retained, Assert.Single(host.Window.GetVisualDescendants().OfType<NoticeBar>()));
            Button safe = Assert.Single(retained.GetVisualDescendants().OfType<Button>(), button =>
                ReferenceEquals(button.Command, numberMismatch
                    ? host.Shell.WorkflowSession.DismissFirmwareNumberMismatchCommand
                    : host.Shell.WorkflowSession.DismissFirmwareIcMismatchCommand));
            Assert.Same(safe, host.Window.FocusManager!.GetFocusedElement());
            safe.Command!.Execute(null);
            host.Render();
            Assert.Same(background, host.Window.FocusManager.GetFocusedElement());
            Assert.False(retained.IsEffectivelyVisible);
        }
        OpenNotice(host.Shell.WorkflowSession, true);
        host.Shell.OpenSettingsCommand.Execute(null);
        Assert.True(host.Shell.IsSettingsModalOpen);
        host.Shell.CloseSettingsCommand.Execute(null);
        host.Shell.WorkflowSession.DismissFirmwareNumberMismatchCommand.Execute(null);
    }

    /// <summary>Cancel and Escape only hide the prompt; the actual Build and direct execution stay blocked.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DismissingNumberNoticeKeepsBuildDisabledAndDirectExecutionProducesNoFile(bool escape)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-dismiss-blocked");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        shell.WorkflowSession.SelectedIc = "NT51927";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectEvidenceCase(
            "ctrlram-replace", "nt51927-3chip-self-20260705");
        // The synchronous SetBaseSlot helper blocks the UI thread and deadlocks once a window is shown.
        shell.ShowReplaceCommand.Execute(null);
        await shell.WorkflowSession.SetSlotFileAsync("replace-base",
            CanonicalCtrlRamTestData.ReplacementPathFor(fixture, "replace-base"), TestContext.Current.CancellationToken);
        await shell.Replace.Inspection.ActiveTask;
        FirmwareSlotViewModel nf = shell.Replace.ReplaceSlots.Single(slot => slot.SlotId == "replace-ctrlram-nf");
        await shell.WorkflowSession.SetSlotFileAsync(nf.SlotId,
            CanonicalCtrlRamTestData.ReplacementPathFor(fixture, nf.SlotId), TestContext.Current.CancellationToken);
        // A person always lets the window update between two picks.
        host.Render();
        await shell.WorkflowSession.RefreshSelectedReplaceFirmwareInspectionsAsync("replace-base");
        host.Render();
        NoticeBar notice = Assert.Single(host.Window.GetVisualDescendants().OfType<NoticeBar>());
        Assert.True(notice.IsEffectivelyVisible);
        Button build = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.Classes.Contains("buildRailAction"));
        Assert.False(build.IsEnabled);
        // The same file also fails its inspection and reveals Retry, which must not take the keyboard.
        Assert.Same(
            Assert.Single(notice.GetVisualDescendants().OfType<Button>(), button =>
                ReferenceEquals(button.Command, shell.WorkflowSession.DismissFirmwareNumberMismatchCommand)),
            host.Window.FocusManager!.GetFocusedElement());
        if (escape) { Press(host.Window, Key.Escape); }
        else
        {
            Button cancel = Assert.Single(notice.GetVisualDescendants().OfType<Button>(), button =>
                ReferenceEquals(button.Command, shell.WorkflowSession.DismissFirmwareNumberMismatchCommand));
            cancel.Command!.Execute(null);
        }
        host.Render();
        // The old surface fails the NoticeBar assertions above; these are retained safety guards.
        // Removing modal blocking without retaining the session gate would fail each guard below.
        Assert.False(notice.IsEffectivelyVisible);
        Assert.True(build.IsEffectivelyVisible);
        Assert.False(build.IsEnabled);
        Assert.False(shell.Replace.CanBuildReplace);
        Assert.False(shell.Replace.BuildReplaceCommand.CanExecute(null));
        string output = workspace.PathFor("must-not-exist.bin");
        await shell.Replace.BuildReplaceCommand.ExecuteAsync(null);
        await shell.Replace.BuildReplaceAsync(output);
        Assert.False(File.Exists(output));
        Assert.False(shell.RunSession.LastRunResult.Succeeded);
        Assert.Equal(IcNumberSelectionTokens.SingleChip, shell.WorkflowSession.SelectedNumber);
    }

    /// <summary>The shell stays usable behind the notice, so a newer IC or mode must retire the IC prompt.</summary>
    [AvaloniaTheory]
    [InlineData("ic")]
    [InlineData("number")]
    [InlineData("merge-mode")]
    [InlineData("replace-mode")]
    public async Task ChangingTheContextBehindTheNoticeClosesTheStaleIcPrompt(string change)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-stale-ic");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        WorkflowSessionPresentationViewModel workflow = shell.WorkflowSession;
        if (change == "replace-mode")
        {
            shell.ShowReplaceCommand.Execute(null);
            // The default IC publishes one Replace mode; NT51926 also publishes General Replace.
            workflow.SelectedIc = "NT51926";
        }
        else
        {
            shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
            // NT51950 publishes more than one chip count; a Number change can drop the slot that raised the prompt.
            if (change == "number") { workflow.SelectedIc = "NT51950"; }
        }
        host.Render();
        FirmwareSlotViewModel slot = new("notice-fixture", "Reference", "Firmware review input", FirmwareSlotKind.Base)
        {
            FilePath = "firmware-review.bin",
        };
        WorkflowInspectionContext context = Assert.IsType<WorkflowInspectionContext>(workflow.ActiveInspectionContext);
        string detected = workflow.IcChoices.First(choice => choice != workflow.SelectedIc);
        _ = workflow.ReconcileFirmwareIcMismatch(context, slot,
            new FirmwareInspectionSnapshot(detected, null, null, null, null, null));
        host.Render();
        Assert.True(workflow.IsFirmwareIcMismatchModalOpen);

        switch (change)
        {
            case "ic":
                workflow.SelectedIc = workflow.IcChoices.First(choice =>
                    choice != workflow.SelectedIc && choice != detected);
                break;
            case "number":
                workflow.SelectedNumber = workflow.NumberSelectionChoices.First(choice =>
                    choice.Token != workflow.SelectedNumber).Token;
                break;
            case "merge-mode":
                shell.Merge.SelectedMergeMode = shell.Merge.MergeModeChoices.First(mode =>
                    mode != shell.Merge.SelectedMergeMode);
                break;
            default:
                shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                Assert.Equal(ExperienceIds.GeneralReplace, shell.Replace.SelectedReplaceMode);
                break;
        }
        host.Render();

        Assert.False(workflow.IsFirmwareIcMismatchModalOpen);
        string current = workflow.SelectedIc;
        workflow.AcceptFirmwareIcMismatchCommand.Execute(null);
        Assert.Equal(current, workflow.SelectedIc);
    }

    /// <summary>A reveal queued just before the surface opens must not take the keyboard either.</summary>
    [AvaloniaFact]
    public void RevealQueuedBeforeTheSurfaceOpensDoesNotTakeTheKeyboard()
    {
        Button background = new();
        Button revealed = new() { IsVisible = false };
        Border surface = new() { IsVisible = false, Child = new Button() };
        FocusOnRevealBehavior.SetIsEnabled(revealed, true);
        FocusOnRevealBehavior.SetKeepsFocus(surface, true);
        Window window = new() { Content = new StackPanel { Children = { background, revealed, surface } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(background.Focus(NavigationMethod.Tab));

        revealed.IsVisible = true;
        surface.IsVisible = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(background, window.FocusManager.GetFocusedElement());
        window.Close();
    }

    /// <summary>Captures the complete window across both languages, themes and supported review widths.</summary>
    [AvaloniaTheory]
    [InlineData(1280, false, false)]
    [InlineData(1280, false, true)]
    [InlineData(1280, true, false)]
    [InlineData(1280, true, true)]
    [InlineData(960, false, false)]
    [InlineData(960, false, true)]
    [InlineData(960, true, false)]
    [InlineData(960, true, true)]
    public async Task NoticeActionsAndDetailsFitReviewMatrix(int width, bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-capture");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, 800, dark, chinese);
        foreach (bool numberMismatch in new[] { false, true })
        {
            if (numberMismatch)
            {
                host.Shell.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
                host.Shell.ShowReplaceCommand.Execute(null);
                host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
                host.Shell.WorkflowSession.SelectedIc = "NT51927";
                host.Shell.WorkflowSession.PromptForFirmwareNumberMismatch(
                    new FirmwareSlotViewModel("notice-fixture", "Reference", "Firmware review input", FirmwareSlotKind.Base)
                    {
                        FilePath = "firmware-review.bin",
                    }, new FirmwareContextSuggestion("NT51927", "3", 3, "1.0.0", 0x5192));
            }
            else
            {
                host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
                FirmwareSlotViewModel slot = new("notice-fixture", "Reference", "Firmware review input", FirmwareSlotKind.Base)
                {
                    FilePath = "firmware-review.bin",
                };
                WorkflowInspectionContext context = Assert.IsType<WorkflowInspectionContext>(host.Shell.WorkflowSession.ActiveInspectionContext);
                _ = host.Shell.WorkflowSession.ReconcileFirmwareIcMismatch(context, slot,
                    new FirmwareInspectionSnapshot("NT51950", null, null, null, null, null));
            }
            host.Render();
            NoticeBar notice = Assert.Single(host.Window.GetVisualDescendants().OfType<NoticeBar>());
            Assert.True(notice.IsEffectivelyVisible);
            NoticeBarModel model = Assert.IsType<NoticeBarModel>(notice.DataContext);
            Assert.Equal(model.Title, AutomationProperties.GetName(notice));
            Assert.Equal(model.Detail, AutomationProperties.GetHelpText(notice));
            foreach (string expected in new[] { model.FileName, model.CurrentValue, model.DetectedValue, model.DetectedContext }
                         .Where(static value => value.Length > 0))
            {
                Assert.Contains(notice.GetVisualDescendants().OfType<TextBlock>(), text =>
                    text.IsEffectivelyVisible && text.Text == expected);
            }
            Rect bounds = WindowBounds(notice, host.Window);
            ContentControl contextHost = Assert.Single(host.Window.GetVisualDescendants().OfType<ContentControl>(),
                control => control.Name == "DeviceContextHost");
            Assert.True(bounds.Top >= WindowBounds(contextHost, host.Window).Bottom);
            // An overlaid fixed-width modal cannot satisfy the shared inline-shell contract.
            Assert.True(bounds.Left >= 0 && bounds.Right <= width);
            foreach (Button action in notice.GetVisualDescendants().OfType<Button>())
            {
                Rect actionBounds = WindowBounds(action, host.Window);
                Assert.True(actionBounds.Width > 0 && actionBounds.Height > 0);
                Assert.True(actionBounds.Left >= bounds.Left && actionBounds.Right <= bounds.Right);
                Assert.True(actionBounds.Bottom <= 800);
            }
            Assert.Contains(notice.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.Text == (numberMismatch ? host.Shell.Text.FirmwareNumberMismatchDetail
                    : host.Shell.Text.FirmwareIcMismatchDetail));
            host.Capture($"firmware-notice-{(numberMismatch ? "number" : "ic")}-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
            if (numberMismatch) { host.Shell.WorkflowSession.DismissFirmwareNumberMismatchCommand.Execute(null); }
        }
    }

    private static Rect WindowBounds(Control control, Window window)
    {
        Point origin = control.TranslatePoint(default, window)!.Value;
        return new Rect(origin, control.Bounds.Size);
    }

    private static void OpenNotice(WorkflowSessionPresentationViewModel workflow, bool numberMismatch)
    {
        if (numberMismatch) { workflow.IsFirmwareNumberMismatchModalOpen = true; }
        else { workflow.IsFirmwareIcMismatchModalOpen = true; }
    }

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        PhysicalKey physical = key == Key.Tab ? PhysicalKey.Tab : PhysicalKey.Escape;
        window.KeyPress(key, modifiers, physical, null);
        window.KeyRelease(key, modifiers, physical, null);
        Dispatcher.UIThread.RunJobs();
    }
}
