using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.Behaviors;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the mismatch toast through the production window, pointer and keyboard.</summary>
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

        // The old modal has no toast, hides the action rail and traps Tab in a cycle.
        ToastCard notice = ActionToast(host.Window);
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
        // This ratchet fails for the former two modal shells and for two waiting toasts.
        ToastCard retained = ActionToast(host.Window);
        foreach (bool numberMismatch in new[] { false, true, false, true })
        {
            Button background = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && ReferenceEquals(button.Command, host.Shell.OpenSettingsCommand));
            Assert.True(background.Focus(NavigationMethod.Tab));
            OpenNotice(host.Shell.WorkflowSession, numberMismatch);
            host.Render();
            Assert.Same(retained, ActionToast(host.Window));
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
        host.Render();
        // The toast floats outside the shell host; without following its state it would stay usable under Settings.
        Assert.False(retained.IsEffectivelyEnabled);
        host.Shell.CloseSettingsCommand.Execute(null);
        host.Render();
        Assert.True(retained.IsEffectivelyEnabled);
        host.Shell.WorkflowSession.DismissFirmwareNumberMismatchCommand.Execute(null);
    }

    /// <summary>Cancel and Escape hide the prompt while Build stays disabled and produces no file.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DismissingNumberNoticeKeepsBuildDisabledAndProducesNoFile(bool escape)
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
        ToastCard notice = ActionToast(host.Window);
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
        // The old surface fails the toast assertions above; these are retained safety guards.
        // Removing modal blocking without retaining the session gate would fail each guard below.
        Assert.False(notice.IsEffectivelyVisible);
        Assert.True(build.IsEffectivelyVisible);
        Assert.False(build.IsEnabled);
        Assert.False(shell.Replace.CanBuildReplace);
        Assert.False(shell.Replace.BuildReplaceCommand.CanExecute(null));
        string output = workspace.PathFor("must-not-exist.bin");
        UiRunResultViewModel before = shell.RunSession.LastRunResult;
        Assert.False(await MainWindow.OpenReplaceBuildSettingsAsync(shell.Replace));
        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.False(File.Exists(output));
        Assert.False(shell.BuildResult.HasLatestCommittedOutput);
        Assert.Same(before, shell.RunSession.LastRunResult);
        Assert.Equal(IcNumberSelectionTokens.SingleChip, shell.WorkflowSession.SelectedNumber);
    }

    /// <summary>The shell stays usable behind the notice, so a newer IC or mode must retire the IC prompt.</summary>
    [AvaloniaTheory]
    [InlineData("ic")]
    [InlineData("number")]
    [InlineData("merge-mode")]
    public async Task ChangingTheContextBehindTheNoticeClosesTheStaleIcPrompt(string change)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-stale-ic");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        WorkflowSessionPresentationViewModel workflow = shell.WorkflowSession;
        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        // NT51950 publishes more than one chip count; a Number change can drop the slot that raised the prompt.
        if (change == "number") { workflow.SelectedIc = "NT51950"; }
        host.Render();
        FirmwareSlotViewModel slot = new("notice-fixture", "Reference", "Firmware review input", FirmwareSlotKind.Base)
        {
            FilePath = "firmware-review.bin",
        };
        WorkflowInspectionContext context = Assert.IsType<WorkflowInspectionContext>(workflow.ActiveInspectionContext);
        string detected = workflow.IcChoices.First(choice => choice != workflow.SelectedIc);
        workflow.ReconcileFirmwareIcMismatch(context, slot,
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
            default: // "merge-mode"
                shell.Merge.SelectedMergeMode = shell.Merge.MergeModeChoices.First(mode =>
                    mode != shell.Merge.SelectedMergeMode);
                break;
        }
        host.Render();

        Assert.False(workflow.IsFirmwareIcMismatchModalOpen);
        string current = workflow.SelectedIc;
        workflow.AcceptFirmwareIcMismatchCommand.Execute(null);
        Assert.Equal(current, workflow.SelectedIc);
    }

    /// <summary>The waiting toast moves nothing, can be clicked, outlives the passive hold and sits above that toast.</summary>
    [AvaloniaFact]
    public async Task WaitingToastFloatsStaysAndStacksAboveThePassiveToast()
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-floating");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        host.Render();
        Control contextRow = host.Window.FindControl<ContentControl>("DeviceContextHost")!;
        Rect before = WindowBounds(contextRow, host.Window);
        Control page = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        Rect pageBefore = WindowBounds(page, host.Window);

        PromptForDetectedIc(shell);
        host.Render();

        // The former inline bar pushed the page below the device context row.
        Assert.Equal(before, WindowBounds(contextRow, host.Window));
        Assert.Equal(pageBefore, WindowBounds(page, host.Window));
        Assert.True(shell.TryShowBuildCompleted(BuildOutcomeTests.CreateRunResult(true, workspace.PathFor("output.bin")), true));
        host.Render();
        ToastCard waiting = ActionToast(host.Window);
        await SettleAsync(host.Window, waiting);
        ToastCard passive = Assert.Single(host.Window.GetVisualDescendants().OfType<ToastCard>(), card => card != waiting);
        Assert.True(passive.IsEffectivelyVisible);
        // The two toasts keep the 12 DIP toast margin between them, no more.
        double gap = WindowBounds(Surface(passive), host.Window).Top - WindowBounds(Surface(waiting), host.Window).Bottom;
        Assert.InRange(gap, 0, 12.5);
        Assert.False(host.Window.FindControl<ContentControl>("ReportToastHost")!.IsHitTestVisible);
        Assert.Empty(passive.GetVisualDescendants().OfType<Button>());
        host.Capture("firmware-notice-ic-stacked-light-en");

        // The passive toast leaves after its hold; the waiting toast has no timer.
        await Task.Delay(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        host.Render();
        Assert.True(waiting.IsEffectivelyVisible);

        Button safe = Assert.Single(waiting.GetVisualDescendants().OfType<Button>(), button =>
            ReferenceEquals(button.Command, shell.WorkflowSession.DismissFirmwareIcMismatchCommand));
        Point centre = safe.TranslatePoint(new Point(safe.Bounds.Width / 2, safe.Bounds.Height / 2), host.Window)!.Value;
        host.Window.MouseDown(centre, MouseButton.Left);
        host.Window.MouseUp(centre, MouseButton.Left);
        host.Render();
        Assert.False(shell.WorkflowSession.IsFirmwareIcMismatchModalOpen);
        Assert.False(waiting.IsEffectivelyVisible);
    }

    /// <summary>The waiting toast sits under every blocking surface, so the keyboard must not reach it there.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoticeThatArrivesUnderAnOpenWindowCannotBeUsedUntilItCloses(bool report)
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-notice-under-window");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        ToastCard toast = ActionToast(host.Window);
        if (report)
        {
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "notice-under-report"), "report.json");
            shell.Reports.ShowReportCommand.Execute(null);
            Assert.True(shell.Reports.IsReportModalOpen);
        }
        else
        {
            shell.MessageCenter.OpenCommand.Execute(null);
            Assert.True(shell.MessageCenter.IsOpen);
        }
        host.Render();

        PromptForDetectedIc(shell);
        host.Render();

        Assert.True(toast.IsVisible);
        Assert.False(toast.IsEffectivelyEnabled);
        Assert.False(toast.IsKeyboardFocusWithin);

        (report ? shell.Reports.CloseReportCommand : shell.MessageCenter.CloseCommand).Execute(null);
        host.Render();
        Assert.True(toast.IsEffectivelyEnabled);
        shell.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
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
                PromptForDetectedIc(host.Shell);
            }
            host.Render();
            ToastCard notice = ActionToast(host.Window);
            Assert.True(notice.IsEffectivelyVisible);
            await SettleAsync(host.Window, notice);
            ToastModel model = Assert.IsType<ToastModel>(notice.DataContext);
            ToastActions actions = Assert.IsType<ToastActions>(model.Actions);
            Border surface = Surface(notice);
            Assert.Equal(model.AccessibleName, AutomationProperties.GetName(surface));
            foreach (string expected in new[] { actions.FileName, actions.CurrentValue, actions.DetectedValue, actions.DetectedContext }
                         .Where(static value => value.Length > 0))
            {
                Assert.Contains(notice.GetVisualDescendants().OfType<TextBlock>(), text =>
                    text.IsEffectivelyVisible && text.Text == expected);
            }
            Rect bounds = WindowBounds(surface, host.Window);
            // The former inline bar sat under the device context row; the toast floats at the top centre.
            Assert.InRange(Math.Abs(bounds.Center.X - (width / 2d)), 0, 0.5);
            Assert.InRange(bounds.Top, 0, 24);
            Assert.InRange(bounds.Width, 0, 460);
            Assert.True(bounds.Left >= 0 && bounds.Right <= width);
            foreach (Button action in notice.GetVisualDescendants().OfType<Button>())
            {
                Rect actionBounds = WindowBounds(action, host.Window);
                Assert.True(actionBounds.Width > 0 && actionBounds.Height > 0);
                Assert.True(actionBounds.Left >= bounds.Left && actionBounds.Right <= bounds.Right);
                Assert.True(actionBounds.Bottom <= 800);
            }
            string detail = numberMismatch
                ? host.Shell.Text.Format("FirmwareNumberMismatchDetail", "firmware-review.bin", 3, actions.CurrentValue)
                : model.Detail;
            Assert.Contains(notice.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == detail);
            if (numberMismatch)
            {
                Assert.Equal(chinese ? "韌體的 IC 數量與所選不同。" : "Firmware IC count differs from the selection.", model.Title);
                Assert.Equal($"{model.Title} {model.Detail}", model.AccessibleName);
                Assert.Equal(chinese
                    ? "切換後，請重新確認 CtrlRAM 輸入。取消會保留目前的選擇，仍無法執行 Build。"
                    : "After switching, check the CtrlRAM inputs again. Cancelling keeps the current selection and leaves Build blocked.",
                    model.Detail.Split('\n')[1]);
            }
            else
            {
                Assert.Contains(chinese ? "因為檔名含有 NT51950" : "Because the file name contains NT51950", model.Detail, StringComparison.Ordinal);
                Assert.Equal(chinese ? "切換到 NT51950" : "Switch to NT51950", actions.AcceptLabel);
            }
            host.Capture($"firmware-notice-{(numberMismatch ? "number" : "ic")}-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
            if (numberMismatch) { host.Shell.WorkflowSession.DismissFirmwareNumberMismatchCommand.Execute(null); }
        }
    }

    private static async Task SettleAsync(Window window, ToastCard card)
    {
        // The entrance slides for 200 ms on the real clock; bounds and pictures are read after it ends.
        TranslateTransform slide = Assert.IsType<TranslateTransform>(card.RenderTransform);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            if (attempt >= 5 && slide.Y == 0 && card.Opacity == 1) { break; }
        }
        Assert.Equal(0, slide.Y);
        Assert.Equal(1, card.Opacity);
        window.UpdateLayout();
    }

    private static void PromptForDetectedIc(MainWindowViewModel shell)
    {
        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        FirmwareSlotViewModel slot = new("notice-fixture", "Reference", "Firmware review input", FirmwareSlotKind.Base)
        {
            FilePath = "firmware-review.bin",
        };
        WorkflowInspectionContext context = Assert.IsType<WorkflowInspectionContext>(shell.WorkflowSession.ActiveInspectionContext);
        shell.WorkflowSession.ReconcileFirmwareIcMismatch(context, slot,
            new FirmwareInspectionSnapshot("NT51950", null, null, null, null, null)
            {
                DetectedIcHintSource = FirmwareIcHintSource.FileName,
            });
    }

    private static ToastCard ActionToast(Window window)
    {
        return Assert.Single(window.GetVisualDescendants().OfType<ToastCard>(), card => card.Name == "ActionToast");
    }

    private static Border Surface(ToastCard card)
    {
        return Assert.Single(card.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("toastSurface"));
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
