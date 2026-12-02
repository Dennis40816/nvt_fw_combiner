using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class BuildOutcomeTests
{
    /// <summary>A new run removes the previous notice at once, and it stays away when that run does not complete.</summary>
    [Theory]
    [InlineData("preview")]
    [InlineData("blocked")]
    [InlineData("failed")]
    [InlineData("partial")]
    public async Task NewRunClosesTheBuildNotice(string outcome)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        ShowBuildNotice(viewModel);
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "second.bin");
        CompositionRunResult source = CreateHistoricalReplaceInspectionResult();
        bool openWhileRunning = true;

        _ = await viewModel.RunSession.RunCompositionAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            build: outcome != "preview",
            (_, _) =>
            {
                openWhileRunning = viewModel.BuildResult.IsOpen;
                return outcome switch
                {
                    "blocked" => throw new CompositionPreRunRefusalException(
                        [new CompositionIssue("AB_FORMAT_CHANGED", "The accepted format publication changed.")]),
                    "partial" => ValueTask.FromResult(CloneRunResult(source, outputPath, source.Report,
                        isDeliveryComplete: false, deliveryFailureMessage: "Second delivery failed.")),
                    _ => throw new InvalidOperationException("No exact CtrlRAM route."),
                };
            },
            (_, _) => { });

        Assert.False(openWhileRunning);
        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>The notice of one workflow does not follow the user to another page or mode.</summary>
    [Theory]
    [InlineData("home")]
    [InlineData("merge")]
    [InlineData("replace-mode")]
    [InlineData("merge-mode")]
    public void LeavingTheWorkflowClosesTheBuildNotice(string destination)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        if (destination == "merge-mode")
        {
            viewModel.ShowMergeCommand.Execute(null);
        }
        else
        {
            // The General Replace choice exists only for an IC that publishes it.
            viewModel.WorkflowSession.SelectedIc = "NT51926";
            OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        }

        ShowBuildNotice(viewModel);

        switch (destination)
        {
            case "home":
                viewModel.ShowHomeCommand.Execute(null);
                break;
            case "merge":
                viewModel.ShowMergeCommand.Execute(null);
                break;
            case "replace-mode":
                viewModel.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                Assert.Equal(ExperienceIds.GeneralReplace, viewModel.Replace.SelectedReplaceMode);
                break;
            default:
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                Assert.Equal(ExperienceIds.GeneralMerge, viewModel.Merge.SelectedMergeMode);
                break;
        }

        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>Changing an input of the workflow makes the notice stale.</summary>
    [Fact]
    public void ChangingAnInputClosesTheBuildNotice()
    {
        using var workspace = TempWorkspace.Create("build-notice-input");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        ShowBuildNotice(viewModel);

        viewModel.SetSlotFile("replace-base", workspace.Write("base.bin", new byte[0x40000]));

        Assert.False(viewModel.BuildResult.IsOpen);
    }

    /// <summary>The notice of a real Standard Merge build stays until one of its inputs changes.</summary>
    [Fact]
    public async Task StandardMergeBuildNoticeClosesWhenAnInputFileChanges()
    {
        using var workspace = TempWorkspace.Create("build-notice-merge-input");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        string output = workspace.PathFor("merged.bin");

        await shell.Merge.BuildMergeAsync(output);

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(shell.BuildResult.IsOpen);

        string replacement = workspace.PathFor("replacement-dp.bin");
        File.Copy(shell.Merge.MergeDpSlot.FilePath!, replacement);
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, replacement,
            TestContext.Current.CancellationToken);

        Assert.False(shell.BuildResult.IsOpen);
        Assert.True(shell.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>The notice of a real CtrlRAM build stays until the Base file changes.</summary>
    [Fact]
    public async Task CtrlRamBuildNoticeClosesWhenTheBaseFileChanges()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("build-notice-ctrlram-input");
        byte[] baseBytes = golden.ReadExpectedOutput(golden.CaseByIc("51926"));
        MainWindowViewModel shell = CreateCtrlRamVersionReadyViewModel(baseBytes, workspace);

        await shell.Replace.BuildReplaceAsync(workspace.PathFor("replaced.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(shell.BuildResult.IsOpen);

        shell.SetSlotFile(CompositionSlotIds.ReplaceBase, workspace.Write("other-base.bin", baseBytes));

        Assert.False(shell.BuildResult.IsOpen);
    }

    /// <summary>Picking another file closes the notice, even when that file cannot be read.</summary>
    [Fact]
    public async Task PickingAnUnreadableFileClosesTheBuildNotice()
    {
        using var workspace = TempWorkspace.Create("build-notice-unreadable");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        await shell.Merge.BuildMergeAsync(workspace.PathFor("merged.bin"));
        Assert.True(shell.BuildResult.IsOpen);
        string unreadable = workspace.Write("unreadable-dp.bin",
            File.ReadAllBytes(shell.Merge.MergeDpSlot.FilePath!));
        using var fileLock = new FileStream(unreadable, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, unreadable,
            TestContext.Current.CancellationToken);

        Assert.False(shell.BuildResult.IsOpen);
    }

    /// <summary>Editing or removing a General mapping row makes the notice stale.</summary>
    [Theory]
    [InlineData(false, "edit")]
    [InlineData(false, "remove")]
    [InlineData(true, "edit")]
    [InlineData(true, "remove")]
    public void ChangingAGeneralMappingClosesTheBuildNotice(bool merge, string change)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        GeneralMappingRowViewModel row;
        if (merge)
        {
            viewModel.ShowMergeCommand.Execute(null);
            viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            viewModel.Merge.AddGeneralMergeMappingCommand.Execute(null);
            row = viewModel.Merge.GeneralMergeMappings[^1];
        }
        else
        {
            viewModel.WorkflowSession.SelectedIc = "NT51926";
            OpenReplace(viewModel, ExperienceIds.GeneralReplace);
            viewModel.Replace.AddGeneralReplaceMappingCommand.Execute(null);
            row = viewModel.Replace.GeneralReplaceMappings[^1];
        }

        ShowBuildNotice(viewModel);

        if (change == "edit")
        {
            row.TargetStartAddress = "not-an-address";
        }
        else
        {
            viewModel.WorkflowSession.RemoveGeneralMappingRow(row);
        }

        Assert.False(viewModel.BuildResult.IsOpen);
    }

    /// <summary>The live region announces the output file, and dismissing the notice returns focus to Build.</summary>
    [AvaloniaTheory]
    [InlineData("close")]
    [InlineData("open-output")]
    [InlineData("open-output-file")]
    [InlineData("close-with-pointer")]
    public async Task BuildNoticeAnnouncesOutputAndReturnsFocusToBuild(string action)
    {
        using var workspace = TempWorkspace.Create("build-notice-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        MainWindowViewModel shell = host.Shell;
        host.Render();
        ShowBuildNotice(shell);
        host.Render();
        BuildCompletedNotice notice = Assert.Single(host.Window.GetVisualDescendants().OfType<BuildCompletedNotice>(),
            control => control.IsEffectivelyVisible);
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(notice));
        string? announced = AutomationProperties.GetName(notice);
        Assert.Contains(shell.Text.BuildCompletedTitle, announced, StringComparison.Ordinal);
        Assert.Contains("firmware.bin", announced, StringComparison.Ordinal);
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        build.IsEnabled = true;
        bool reveal = action is "open-output" or "open-output-file";
        Button dismiss = !reveal
            ? Assert.Single(notice.GetVisualDescendants().OfType<Button>(),
                button => ReferenceEquals(button.Command, shell.BuildResult.CloseCommand))
            : Assert.Single(notice.GetVisualDescendants().OfType<Button>(), button =>
                ReferenceEquals(button.Command, shell.BuildResult.RevealOutputCommand) &&
                button.Classes.Contains("fileRevealAction") == (action == "open-output-file"));
        if (reveal)
        {
            // The test host cannot open a folder; stand in for the successful reveal, which closes the notice.
            dismiss.Command = new RelayCommand(() => shell.BuildResult.CloseCommand.Execute(null));
        }

        if (action == "close-with-pointer")
        {
            Point center = dismiss.TranslatePoint(new(dismiss.Bounds.Width / 2, dismiss.Bounds.Height / 2),
                host.Window)!.Value;
            host.Window.MouseDown(center, MouseButton.Left);
            host.Window.MouseUp(center, MouseButton.Left);
        }
        else
        {
            Assert.True(dismiss.Focus(NavigationMethod.Tab));
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }

        Dispatcher.UIThread.RunJobs();
        host.Render();

        Assert.False(shell.BuildResult.IsOpen);
        Assert.Same(build, host.Window.FocusManager?.GetFocusedElement());
        // A pointer dismissal must not draw the keyboard focus ring on Build.
        Assert.Equal(action != "close-with-pointer", build.Classes.Contains(":focus-visible"));
    }

    /// <summary>In the narrow Replace layout the last content can still be scrolled above the rail with the notice.</summary>
    [AvaloniaFact]
    public async Task NarrowReplaceContentScrollsAboveTheBuildNotice()
    {
        using var workspace = TempWorkspace.Create("build-notice-narrow");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 940, 700);
        host.Window.WindowState = WindowState.Normal;
        MainWindowViewModel shell = host.Shell;
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        host.Render();
        ShowBuildNotice(shell);
        host.Render();
        BuildCompletedNotice notice = Assert.Single(host.Window.GetVisualDescendants().OfType<BuildCompletedNotice>(),
            control => control.IsEffectivelyVisible);
        ContentControl page = Assert.Single(host.Window.GetVisualDescendants().OfType<ContentControl>(),
            control => control.Name == "ReplacePageHost");
        ScrollViewer scroll = Assert.IsType<ScrollViewer>(page.FindAncestorOfType<ScrollViewer>());

        scroll.ScrollToEnd();
        host.Render();

        double pageBottom = page.TranslatePoint(new(0, page.Bounds.Height), host.Window)!.Value.Y;
        double noticeTop = notice.TranslatePoint(default, host.Window)!.Value.Y;
        Assert.True(pageBottom <= noticeTop, $"page bottom {pageBottom} is under the notice at {noticeTop}");
    }

    private static void ShowBuildNotice(MainWindowViewModel viewModel)
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        Assert.True(viewModel.BuildResult.IsOpen);
    }
}
