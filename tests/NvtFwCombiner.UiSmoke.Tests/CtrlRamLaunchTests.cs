using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.AbMergeLaunchTests;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Command-line input loading uses the real startup and Browse inspection owners, never a run.</summary>
public sealed class CtrlRamLaunchTests
{
    private static string FixturePath(string relative)
    {
        return RepositoryPaths.FromTestData(
            "golden/canonical/NT51950/ctrlram-replace/fw2.0.0/single/" +
            "nt51950-fw200-single-auto-prj-676-20260717/" + relative);
    }

    private static string BasePath => FixturePath("expected/NT51950_Flashcode_BOE1540_Faurecia_Chery_D86T80_20260709.bin");
    private static string NfPath => FixturePath("inputs/postbuild/nt51950-postbuild-nf-ctrlram.bin");
    private static string NormalPath => FixturePath("inputs/postbuild/nt51950-postbuild-normal-ctrlram.bin");
    private static string VnPath => FixturePath("inputs/postbuild/nt51950-postbuild-vn-ctrlram.bin");
    private static string[] Arguments => ["--workflow", "ctrlram-replace", "--ic", "NT51950",
        "--ic-num", "single", "--base", BasePath, "--ctrlram", "replace-ctrlram-nf=" + NfPath];

    /// <summary>The input workflow selects Replace without requiring an additional page option.</summary>
    [Fact]
    public void ExplicitCtrlRamInputsSelectReplacePage()
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(Arguments);
        Assert.Empty(options.Issues);
        Assert.Equal(ShellPage.Replace, options.Page);
        CtrlRamLaunchRequest request = Assert.IsType<CtrlRamLaunchRequest>(options.CtrlRam);
        Assert.Equal("NT51950", request.IcId);
        Assert.Equal("single", request.Number);
        Assert.Equal(BasePath, request.BasePath);
        Assert.Equal(new CtrlRamLaunchInput("replace-ctrlram-nf", NfPath), Assert.Single(request.Inputs));
    }

    /// <summary>Repeated slots are supported; file paths retain spaces and equals signs.</summary>
    [Fact]
    public void InlineArgumentsRetainPathsAndMultipleDistinctSlots()
    {
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow=ctrlram-replace", "--ic=NT51950",
            "--ic-num=single", "--base=folder with spaces/base.bin",
            "--ctrlram=replace-ctrlram-nf=folder with spaces/nf=1.bin", "--ctrlram=replace-ctrlram-vn=vn.bin"]);
        Assert.Empty(options.Issues);
        CtrlRamLaunchRequest request = Assert.IsType<CtrlRamLaunchRequest>(options.CtrlRam);
        Assert.Equal(Path.GetFullPath("folder with spaces/base.bin"), request.BasePath);
        Assert.Equal<CtrlRamLaunchInput>([new("replace-ctrlram-nf", Path.GetFullPath("folder with spaces/nf=1.bin")),
            new("replace-ctrlram-vn", Path.GetFullPath("vn.bin"))], request.Inputs);
    }

    /// <summary>Conflicts and unknown arguments fail closed for file-loading startup.</summary>
    [Theory]
    [InlineData("--ic", "NT51951")]
    [InlineData("--base", "another.bin")]
    [InlineData("--workflow", "ctrlram-replace")]
    [InlineData("--page", "merge")]
    [InlineData("--page", "settings")]
    [InlineData("--report", "run.json")]
    [InlineData("--ctrlram", "replace-ctrlram-nf=other.bin")]
    [InlineData("--ctrlram", "missing-assignment")]
    [InlineData("--ctrlram", "replace-ctrlram-vn=")]
    [InlineData("--ctrlram", "=vn.bin")]
    [InlineData("--ctrlram", " =vn.bin")]
    [InlineData("--build", "true")]
    public void ConflictingInputLaunchNeverProducesARequest(string option, string value)
    {
        UiLaunchOptions options = UiLaunchOptions.Parse([.. Arguments, option, value]);
        Assert.NotEmpty(options.Issues);
        Assert.Null(options.CtrlRam);
    }

    /// <summary>A Merge input conflicts with a complete CtrlRAM request and leaves the startup page unset.</summary>
    [Theory]
    [InlineData("--dp")]
    [InlineData("--tp")]
    [InlineData("--tp-a")]
    [InlineData("--tp-b")]
    public void MergeInputRejectsCtrlRamWithoutSelectingReplace(string option)
    {
        UiLaunchOptions options = UiLaunchOptions.Parse([.. Arguments, option, "other.bin"]);
        _ = Assert.Single(options.Issues);
        Assert.False(options.HasStartupInputs);
        Assert.Null(options.Page);
    }

    /// <summary>Partial command lines cannot silently load into a default context.</summary>
    [Theory]
    [InlineData("--workflow")]
    [InlineData("--workflow", "ctrlram-replace")]
    [InlineData("--base", "base.bin")]
    public void IncompleteInputLaunchReportsArgumentIssues(params string[] args)
    {
        Assert.NotEmpty(UiLaunchOptions.Parse(args).Issues);
    }

    /// <summary>The real window loads inputs and restores interaction without Preview or Build.</summary>
    [AvaloniaFact]
    public async Task RealStartupLoadsCtrlRamAndStopsBeforeAnyRun()
    {
        string[] startupArguments = [.. Arguments,
            "--ctrlram", "replace-ctrlram-normal=" + NormalPath,
            "--ctrlram", "replace-ctrlram-vn=" + VnPath];
        using var workspace = TempWorkspace.Create("ctrlram-launch");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        var execution = new NoRunExecution();
        PresentationCompositionServices original = services.Composition;
        services = new(new(original.Capabilities, original.StandardMergeAuthoring, original.AbMergeAuthoring,
            original.GeneralAuthoring, original.SavedRuleAuthoring, original.CtrlRamAuthoring,
            original.FirmwareInspection, original.OutputNaming, execution), services.FileReveal, services.SupportMatrix,
            services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
            services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader, services.LocalFiles, services.LocalStateDirectory);
        using var window = new MainWindow(UiLaunchOptions.Parse(startupArguments), StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            Assert.Equal(ShellPage.Replace, shell.SelectedPage);
            Assert.Equal("NT51950", shell.WorkflowSession.SelectedIc);
            Assert.Equal("single", shell.WorkflowSession.SelectedNumber);
            Assert.Equal(ExperienceIds.CtrlRamReplace, shell.Replace.SelectedReplaceMode);
            Assert.Equal(BasePath, shell.Replace.ReplaceBaseSlot.FilePath);
            Assert.Equal("D86-00", Assert.Single(shell.Replace.ReplaceBaseSlot.FirmwareFacts,
                fact => fact.Label == "DP Version").Value);
            FirmwareSlotViewModel nf = Assert.Single(shell.Replace.ReplaceSlots, s => s.SlotId == "replace-ctrlram-nf");
            Assert.Equal(NfPath, nf.FilePath);
            Assert.True(nf.IsSemanticStateVerified);
            FirmwareSlotViewModel normal = Assert.Single(shell.Replace.ReplaceSlots, s => s.SlotId == "replace-ctrlram-normal");
            Assert.Equal(NormalPath, normal.FilePath);
            Assert.True(normal.IsSemanticStateWarning);
            Assert.NotNull(normal.IssueCard);
            FirmwareSlotViewModel vn = Assert.Single(shell.Replace.ReplaceSlots, s => s.SlotId == "replace-ctrlram-vn");
            Assert.Equal(VnPath, vn.FilePath);
            Assert.NotEmpty(shell.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments);
            Assert.Empty(shell.Reports.ReportHistoryEntries);
            Assert.False(shell.Reports.HasLoadedReport);
            Grid shellInteractionHost = window.FindControl<Grid>("ShellInteractionHost")!;
            Assert.True(shellInteractionHost.IsEnabled);
            Assert.True(shellInteractionHost.IsHitTestVisible);
            Assert.False(window.FindControl<ContentControl>("CatalogLoadingSurfaceHost")!.IsVisible);
            Assert.Equal(0, execution.Calls);

            ToggleButton warningBadge = Assert.Single(window.GetVisualDescendants().OfType<ToggleButton>(),
                control => control.Classes.Contains("slotStateAction") && ReferenceEquals(control.DataContext, normal));
            Assert.True(warningBadge.IsEffectivelyEnabled);
            Assert.True(warningBadge.IsEffectivelyVisible);
            ToolTip warningTip = Assert.IsType<ToolTip>(ToolTip.GetTip(warningBadge));
            warningBadge.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.MouseMove(new Point(4, 4), RawInputModifiers.None);
            Point badgeCenter = warningBadge.TranslatePoint(
                new Point(warningBadge.Bounds.Width / 2, warningBadge.Bounds.Height / 2), window)!.Value;
            Assert.InRange(badgeCenter.X, 0, window.ClientSize.Width);
            Assert.InRange(badgeCenter.Y, 0, window.ClientSize.Height);
            window.MouseMove(badgeCenter, RawInputModifiers.None);
            var tooltipWait = System.Diagnostics.Stopwatch.StartNew();
            while ((!warningBadge.IsPointerOver || !ToolTip.GetIsOpen(warningBadge)) &&
                tooltipWait.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(10, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Assert.True(warningBadge.IsPointerOver && ToolTip.GetIsOpen(warningBadge),
                "Timed out waiting for the pointer to enter the warning badge and its tooltip to open.");

            // An open popup can still be fading in or awaiting its final layout.
            bool TooltipIsPending()
            {
                return !warningBadge.IsPointerOver || !ToolTip.GetIsOpen(warningBadge) ||
                    TopLevel.GetTopLevel(warningTip) is null || !warningTip.IsEffectivelyVisible || warningTip.Opacity < 1 ||
                    !warningTip.IsMeasureValid || !warningTip.IsArrangeValid ||
                    warningTip.Bounds.Width <= 0 || warningTip.Bounds.Height <= 0;
            }
            tooltipWait.Restart();
            while (TooltipIsPending() && tooltipWait.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(10, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                warningTip.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Assert.False(TooltipIsPending(),
                "Timed out waiting for the open warning tooltip to become fully visible and finish layout with nonempty bounds.");

            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Assert.True(warningBadge.IsPointerOver);
            Assert.True(ToolTip.GetIsOpen(warningBadge));
            Assert.Same(normal, warningTip.DataContext);
            string[] tipText = [.. warningTip.GetVisualDescendants().OfType<TextBlock>()
                .Where(block => block.IsEffectivelyVisible && block.Bounds.Height > 0)
                .Select(block => block.Text ?? string.Empty)];
            Assert.Contains(normal.Title, tipText);
            Assert.Contains(normal.IssueCard!.Summary, tipText);
            string evidenceDirectory = Path.Combine(
                Assert.IsType<string>(Environment.GetEnvironmentVariable("NFC_TEST_AREA_ROOT")),
                "evidence", "v114-ctrlram-slot47");
            _ = Directory.CreateDirectory(evidenceDirectory);
            using (Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame())
            {
                Assert.NotNull(frame);
                frame.SavePng(Path.Combine(evidenceDirectory, "main-window-normal-warning.png"));
            }

            window.MouseMove(new Point(4, 4), RawInputModifiers.None);
            tooltipWait.Restart();
            while ((warningBadge.IsPointerOver || ToolTip.GetIsOpen(warningBadge)) &&
                tooltipWait.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(10, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Assert.True(!warningBadge.IsPointerOver && !ToolTip.GetIsOpen(warningBadge),
                "Timed out waiting for the pointer to leave the warning badge and its tooltip to close.");

            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Assert.False(warningBadge.IsPointerOver);
            Assert.False(ToolTip.GetIsOpen(warningBadge));
            Assert.True(warningBadge.Focus(NavigationMethod.Tab));
            Dispatcher.UIThread.RunJobs();
            Assert.True(ToolTip.GetIsOpen(warningBadge));

            MainWindowViewModel manual = PresentationTestHost.CreateProductViewModel();
            manual.BeginCtrlRamReplaceFromHomeCommand.Execute(null);
            manual.WorkflowSession.WorkflowContextSetup.SelectedIc = "NT51950";
            manual.WorkflowSession.WorkflowContextSetup.SelectedNumber = "single";
            manual.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);
            await manual.WorkflowSession.SetSlotFileAsync("replace-base", BasePath, TestContext.Current.CancellationToken);
            await manual.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", NfPath, TestContext.Current.CancellationToken);
            await manual.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal", NormalPath, TestContext.Current.CancellationToken);
            await manual.WorkflowSession.SetSlotFileAsync("replace-ctrlram-vn", VnPath, TestContext.Current.CancellationToken);
            Assert.Equal(manual.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments.Select(segment =>
                (UiCompositionRunner.FormatMemoryRange(segment.Range), manual.Text.GetMemorySourceLabel(segment))),
                shell.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments.Select(segment =>
                    (UiCompositionRunner.FormatMemoryRange(segment.Range), shell.Text.GetMemorySourceLabel(segment))));
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Unsupported choices never fall back to a different IC or Number.</summary>
    [Theory]
    [InlineData("NT51952", "single")]
    [InlineData("NT51950", "99")]
    public async Task UnavailableContextDoesNotSelectAnyFiles(string ic, string number)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        CtrlRamLaunchRequest request = UiLaunchOptions.Parse(Arguments).CtrlRam! with { IcId = ic, Number = number };
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => MainWindow.ApplyCtrlRamLaunchAsync(
            shell, request, TestContext.Current.CancellationToken));
        Assert.False(shell.HasSelectedFiles);
        Assert.Equal(ShellPage.Home, shell.SelectedPage);
        Assert.False(shell.WorkflowSession.IsWorkflowContextModalOpen);
    }

    /// <summary>Every requested slot is validated before any replacement path is selected.</summary>
    [Theory]
    [InlineData("not-a-slot")]
    [InlineData("replace-base")]
    public async Task UnknownSlotDoesNotPartiallySelectReplacementInputs(string invalidSlot)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        CtrlRamLaunchRequest original = UiLaunchOptions.Parse(Arguments).CtrlRam!;
        CtrlRamLaunchRequest request = original with { Inputs = [.. original.Inputs, new(invalidSlot, NfPath)] };
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => MainWindow.ApplyCtrlRamLaunchAsync(
            shell, request, TestContext.Current.CancellationToken));
        Assert.Equal(BasePath, shell.Replace.ReplaceBaseSlot.FilePath);
        Assert.All(shell.Replace.ReplaceSlots.Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam), slot => Assert.False(slot.HasFile));
    }

    /// <summary>A missing Base retains the existing diagnostic and does not attempt later selections.</summary>
    [Fact]
    public async Task MissingBaseStopsAtTheExistingInputError()
    {
        using var workspace = TempWorkspace.Create("ctrlram-launch-missing");
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        CtrlRamLaunchRequest request = UiLaunchOptions.Parse(Arguments).CtrlRam! with { BasePath = workspace.PathFor("missing.bin") };
        await MainWindow.ApplyCtrlRamLaunchAsync(shell, request, TestContext.Current.CancellationToken);
        Assert.True(shell.Replace.ReplaceBaseSlot.IsSemanticStateError);
        Assert.All(shell.Replace.ReplaceSlots.Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam), slot => Assert.False(slot.HasFile));
        Assert.False(shell.Reports.HasLoadedReport);
    }

    /// <summary>A real Base number mismatch stays pending and prevents later CtrlRAM selection.</summary>
    [Fact]
    public async Task BaseNumberMismatchIsNotAcceptedAutomatically()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        CtrlRamLaunchRequest request = UiLaunchOptions.Parse(Arguments).CtrlRam! with
        {
            IcId = "NT51926",
            BasePath = golden.ExpectedOutputPath(golden.CaseByIc("51926", "nt51926-gen-flash")),
            Inputs = [new("replace-ctrlram-vn", NfPath)],
        };
        await MainWindow.ApplyCtrlRamLaunchAsync(shell, request, TestContext.Current.CancellationToken);
        Assert.True(shell.WorkflowSession.IsFirmwareNumberMismatchModalOpen);
        Assert.Equal("single", shell.WorkflowSession.SelectedNumber);
        Assert.All(shell.Replace.ReplaceSlots.Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam),
            slot => Assert.False(slot.HasFile));
        Assert.False(shell.Reports.HasLoadedReport);
    }

    /// <summary>Cancellation or existing user work cannot trigger automatic input replacement.</summary>
    [Fact]
    public async Task CancelledOrOccupiedSessionDoesNotLoadInputs()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        CtrlRamLaunchRequest request = UiLaunchOptions.Parse(Arguments).CtrlRam!;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MainWindow.ApplyCtrlRamLaunchAsync(shell, request, cancellation.Token));
        Assert.False(shell.HasSelectedFiles);
        shell.ShowReplaceCommand.Execute(null);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => MainWindow.ApplyCtrlRamLaunchAsync(
            shell, request, TestContext.Current.CancellationToken));
        Assert.False(shell.HasSelectedFiles);
    }
}
