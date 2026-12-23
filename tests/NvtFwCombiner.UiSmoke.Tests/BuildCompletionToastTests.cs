using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Build completion uses the one passive shell toast and the persistent output rail.</summary>
public sealed class BuildCompletionToastTests
{
    /// <summary>Real Build publication announces localized completion and every delivered file at the window's top centre.</summary>
    [AvaloniaTheory]
    [InlineData(false, 1280, false, false)]
    [InlineData(false, 940, true, true)]
    [InlineData(true, 1280, true, false)]
    [InlineData(true, 940, false, true)]
    public async Task SuccessfulBuildPublishesOneAccessibleCompletionToast(
        bool replace, int width, bool chinese, bool additionalOutput)
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-completion-toast");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, 800, dark: chinese, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        MainWindowViewModel shell = host.Shell;
        if (replace)
        {
            OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        }
        host.Render();
        Control page = host.Window.FindControl<Control>("ShellInteractionHost")!;
        Assert.True(page.Focus(NavigationMethod.Tab));
        int historyCount = shell.Reports.ReportHistoryCount;
        CompositionRunResult source = CreateHistoricalReplaceInspectionResult();
        CompositionRunResult completed = CloneRunResult(source, workspace.PathFor("firmware.bin"), source.Report,
            deliveryArtifacts: additionalOutput
                ? [new CompositionDeliveryArtifact("ab-a-flashcode", workspace.PathFor("a.bin"), "a.bin",
                    0x40000, new ByteRange(0, 0x40000), "a-hash")]
                : [],
            isDeliveryComplete: true);
        CompositionRunContext context = replace
            ? shell.Replace.CaptureRunContext(shell.Replace.SelectedReplaceMode, build: true)
            : shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true);

        UiRunResultViewModel? result = await shell.RunSession.RunCompositionAsync(
            context, build: true, (_, _) => ValueTask.FromResult<CompositionRunOutcome>(completed), (_, _) => { });
        host.Render();

        // These preserve existing successful-run/history/focus behavior; they already passed with the notice.
        Assert.True(Assert.IsType<UiRunResultViewModel>(result).Succeeded);
        Assert.Equal(historyCount + 1, shell.Reports.ReportHistoryCount);
        Assert.False(shell.Reports.IsReportModalOpen);
        Assert.Same(page, host.Window.FocusManager?.GetFocusedElement());

        // Previously Build only opened the notice; the shell toast contained the generated-report message.
        string title = chinese ? "Build 完成" : "Build complete";
        string names = additionalOutput ? "firmware.bin" + Environment.NewLine + "a.bin" : "firmware.bin";
        Assert.True(shell.Reports.HasReportToast);
        Assert.Equal(title, shell.Reports.ShellToastTitle);
        Assert.Equal(names, shell.Reports.ReportToastText);
        Border toast = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("toastSurface"));
        Assert.True(toast.IsEffectivelyVisible);
        Assert.Equal(title + ". " + names, AutomationProperties.GetName(toast));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(toast));
        Assert.Contains(toast.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == title);
        Assert.Contains(toast.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == names);
        Rect bounds = host.Bounds(toast);
        Assert.InRange(Math.Abs(bounds.Center.X - (host.Window.ClientSize.Width / 2)), 0, 0.5);
        Assert.InRange(bounds.Top, 0, 24);
        Assert.InRange(bounds.Right, 0, host.Window.ClientSize.Width);

        // The former notice hid the rail shortcut and added output/folder/close buttons outside it.
        Assert.True(shell.IsLatestOutputActionVisible);
        Button folder = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && ReferenceEquals(button.Command, shell.BuildResult.RevealOutputCommand));
        Assert.Contains(folder.GetVisualAncestors(), ancestor => ancestor is BuildActions);
        Assert.All(host.Window.GetVisualDescendants().OfType<Button>().Where(button =>
            ReferenceEquals(button.Command, shell.BuildResult.RevealOutputCommand)), button =>
                Assert.Contains(button.GetVisualAncestors(), ancestor => ancestor is BuildActions));
        Assert.Empty(toast.GetVisualDescendants().OfType<Button>());
        Assert.False(host.Window.FindControl<ContentControl>("ReportToastHost")!.IsHitTestVisible);
    }

    /// <summary>The unmodified production hold timer dismisses completion at its single default; the rail opens the newest file afterwards.</summary>
    [AvaloniaFact]
    public async Task DefaultTimerDismissesToastAndRailStillOpensLatestOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-default-time");
        RecordingRevealService reveal = new();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, fileReveal: reveal);
        MainWindowViewModel shell = host.Shell;
        TaskCompletionSource dismissed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void Observe(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(ReportPresentationViewModel.HasReportToast) && !shell.Reports.HasReportToast)
            {
                _ = dismissed.TrySetResult();
            }
        }
        shell.Reports.PropertyChanged += Observe;
        try
        {
            // The wait below only bounds the dismissal from above, so also pin the shared three-second hold.
            Assert.Equal(TimeSpan.FromSeconds(3), ReportToastHold(host.Window).Interval);
            Assert.True(shell.TryShowBuildCompleted(BuildOutcomeTests.CreateRunResult(true, workspace.PathFor("old.bin")), true));
            string latest = workspace.PathFor("latest.bin");
            Assert.True(shell.TryShowBuildCompleted(BuildOutcomeTests.CreateRunResult(true, latest), true));
            host.Render();
            // Before the change direct completion did not populate the shared toast at all.
            Assert.Equal("latest.bin", shell.Reports.ReportToastText);
            Assert.True(shell.Reports.HasReportToast);
            Button folder = host.Window.BuildPart<Button>("Merge", "LatestOutputButton");
            Assert.True(folder.Focus(NavigationMethod.Tab));

            // Await the real timer event, without changing its interval or calling a private tick handler.
            await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            host.Render();

            // The old completion panel persisted indefinitely and hid this shortcut until manually dismissed.
            Assert.False(shell.Reports.HasReportToast);
            Assert.False(host.Window.FindControl<ContentControl>("ReportToastHost")!.IsEffectivelyVisible);
            Assert.True(folder.IsEffectivelyVisible);
            Assert.Same(folder, host.Window.FocusManager?.GetFocusedElement());
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            // Exact latest-path retention already existed; retaining it across automatic dismissal is the regression.
            Assert.Equal([latest], reveal.Paths);
            Assert.Equal(latest, shell.BuildResult.LatestCommittedOutputPath);
            Assert.False(shell.Reports.HasReportToast);
        }
        finally
        {
            shell.Reports.PropertyChanged -= Observe;
        }
    }

    /// <summary>The toast has the strong accent frame and slides in from above while it fades in, so the user notices it.</summary>
    [AvaloniaFact]
    public async Task ToastHasStrongFrameAndEntersWithSlideAndFade()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-entrance");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        ContentControl toastHost = host.Window.FindControl<ContentControl>("ReportToastHost")!;
        TranslateTransform slide = Assert.IsType<TranslateTransform>(toastHost.RenderTransform);
        // The animation clock follows real time, so record every value instead of sampling one frame.
        List<double> offsets = [];
        List<double> opacities = [];
        slide.PropertyChanged += (_, args) =>
        {
            if (args.Property == TranslateTransform.YProperty) { offsets.Add(slide.Y); }
        };
        toastHost.PropertyChanged += (_, args) =>
        {
            if (args.Property == Visual.OpacityProperty) { opacities.Add(toastHost.Opacity); }
        };

        Assert.True(host.Shell.TryShowBuildCompleted(BuildOutcomeTests.CreateRunResult(true, workspace.PathFor("output.bin")), true));
        // Only the entrance is under test: stop the hold so that a slow runner cannot reach the fade-out.
        DispatcherTimer hold = ReportToastHold(host.Window);
        Assert.True(hold.IsEnabled);
        hold.Stop();
        host.Render();
        Border toast = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("toastSurface"));
        Assert.True(host.Window.TryFindResource("NfcAccentBorderStrongBrush", host.Window.ActualThemeVariant, out object? frame));
        Assert.Same(frame, toast.BorderBrush);
        Assert.Equal(2, toast.BorderThickness.Left);

        for (int attempt = 0; attempt < 40 && !(offsets.Any(y => y < 0) && slide.Y == 0 && toastHost.Opacity == 1); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        // It starts above its final place and below full opacity, then settles.
        Assert.Contains(offsets, y => y < 0);
        Assert.Contains(opacities, value => value < 1);
        Assert.Equal(0, slide.Y);
        Assert.Equal(1, toastHost.Opacity);
    }

    private static DispatcherTimer ReportToastHold(Window window)
    {
        return (DispatcherTimer)window.GetType()
            .GetField("_reportToastHoldTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
    }

    /// <summary>Completion adds no keyboard stops and leaves both directions of the rail's normal Tab order intact.</summary>
    [AvaloniaFact]
    public async Task ToastPreservesFocusAndRailTabOrder()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-tab-order");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(build.Focus(NavigationMethod.Tab));
        Assert.True(host.Shell.TryShowBuildCompleted(BuildOutcomeTests.CreateRunResult(true, workspace.PathFor("output.bin")), true));
        host.Render();
        // Keeping focus already worked; the old notice then inserted its own Tab stops and hid the rail folder.
        Assert.Same(build, host.Window.FocusManager?.GetFocusedElement());
        Button folder = host.Window.BuildPart<Button>("Merge", "LatestOutputButton");
        host.Window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
        host.Window.KeyRelease(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(folder, host.Window.FocusManager?.GetFocusedElement());
        host.Window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        host.Window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Same(build, host.Window.FocusManager?.GetFocusedElement());
    }

    private sealed class RecordingRevealService : IFileRevealService
    {
        internal List<string?> Paths { get; } = [];

        public bool TryRevealFile(string? filePath)
        {
            Paths.Add(filePath);
            return true;
        }
    }
}
