using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Contracts.Configuration;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>The real AB slot info shows each accepted raw-byte name before opening output settings.</summary>
    [AvaloniaFact]
    public async Task EventBufferFormatNamesAppearInMainWindowTpSlotInfo()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-format-names");
        PresentationHostServices services = await ReportControlTestHost.CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default)
        { Width = 1440, Height = 1000 };
        try
        {
            window.Show();
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            MainWindowViewModel viewModel = Assert.IsType<MainWindowViewModel>(window.DataContext);
            viewModel.SelectedTheme = "Light";
            viewModel.ShowMergeCommand.Execute(null);
            viewModel.WorkflowSession.SelectedIc = "NT51950";
            viewModel.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
            viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
            await viewModel.WorkflowSession.SetAbDummyDpModeAsync(true, TestContext.Current.CancellationToken);
            byte[] tp = new byte[0x37000];
            tp[0x22200] = 0x31;
            tp[0x22201] = 0xCE;
            tp[0x2220C] = 0xA3;
            tp[0x36000] = 0x42;
            tp[0x36001] = 0xBD;
            tp[0x36017] = 1;
            new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x36FFC);
            await viewModel.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("TPA_STLA.bin", tp), TestContext.Current.CancellationToken);
            tp[0x2220C] = 0xA4;
            await viewModel.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("TPB_INX.bin", tp), TestContext.Current.CancellationToken);
            foreach (FirmwareSlotViewModel slot in viewModel.Merge.AbMergeSlots)
            {
                slot.IsAdditionalFirmwareFactsExpanded = true;
            }
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            TextBlock[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>()];
            foreach (string expected in new[] { "Auto STLA v1 (0xA3)", "Auto INX v7 (0xA4)" })
            {
                TextBlock label = Assert.Single(texts, text => text.Text == expected);
                Assert.True(label.IsEffectivelyVisible);
                Assert.True(label.Bounds.Width > 0 && label.Bounds.Height > 0);
            }
            string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
            if (!string.IsNullOrWhiteSpace(outputDirectory))
            {
                _ = Directory.CreateDirectory(outputDirectory);
                using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
                Assert.NotNull(frame);
                frame.SavePng(Path.Combine(outputDirectory, "event-buffer-tp-slot-info-light-en.png"));
            }
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }

    /// <summary>Explicit reload accepts external changes and cannot replace an unsaved editor draft.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventBufferFormatExplicitReloadRecoversExternalChangesWithoutDiscardingDraft(bool invalid)
    {
        var storage = new EventBufferFormatStorage();
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        CommunityToolkit.Mvvm.Input.IAsyncRelayCommand reload = viewModel.Settings.ReloadEventBufferFormatCommand;
        int reapplies = 0;
        viewModel.Settings.ReapplyEventBufferFormatAsync = () => { reapplies++; return Task.FromResult(true); };
        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.AliasName = "Unsaved";
        storage.Stored = new(new(1, invalid ? "wrong-scope" : "event-buffer-format",
            [new("desay", "External", ["0xA6"])]), new string('b', 64));
        Assert.False(reload.CanExecute(null));
        await reload.ExecuteAsync(null);
        Assert.Equal("Unsaved", row.AliasName);
        Assert.Equal(0, reapplies);
        viewModel.Settings.DiscardEventBufferFormatChangesCommand.Execute(null);
        Assert.True(reload.CanExecute(null));
        var readHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        storage.ReadHold = readHold;
        Task loading = reload.ExecuteAsync(null);
        try
        {
            Assert.True(viewModel.Settings.IsEventBufferFormatLoading);
            Assert.False(reload.CanExecute(null));
            Assert.False(viewModel.Settings.CanSaveEventBufferFormat);
            Assert.False(viewModel.Settings.RequestSettingsClose());
        }
        finally
        {
            readHold.SetResult();
        }
        await loading;
        Assert.Equal(1, reapplies);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        Assert.Equal(invalid ? EventBufferFormatConfigurationStatus.Invalid : EventBufferFormatConfigurationStatus.Ready,
            session.Current.Status);
        if (invalid)
        {
            Assert.Null(session.Current.Configuration);
            Assert.Equal(viewModel.Text.EventBufferFormatScopeMismatchLabel, viewModel.Settings.EventBufferFormatStatus);
        }
        else
        {
            Assert.Equal("External", Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName);
            Assert.Equal([0xA6], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
        }
    }

    /// <summary>Declaration-only slots have honest pending-size text; exact contracts retain numeric requirements.</summary>
    [Theory]
    [InlineData(false, "dp-ab")]
    [InlineData(false, "tp-a")]
    [InlineData(false, "tp-b")]
    [InlineData(true, "dp-ab")]
    [InlineData(true, "tp-a")]
    [InlineData(true, "tp-b")]
    public void EventBufferFormatDeclarationDescriptionsDoNotInventSizes(bool chinese, string role)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var input = new CompiledAuthoringInputBinding("slot", "space", role);
        string pending = text.GetAbCard(input).Description;
        Assert.Contains(chinese ? "偵測格式後" : "after format detection", pending, StringComparison.Ordinal);
        string compiled = text.GetAbCard(input with { RequiredEndExclusive = 0x37000 }).Description;
        Assert.Contains(chinese ? "必要 prefix" : "Required prefix", compiled, StringComparison.Ordinal);
        Assert.DoesNotContain(chinese ? "偵測格式後" : "after format detection", compiled, StringComparison.Ordinal);
        _ = Assert.Throws<InvalidOperationException>(() => text.GetAbCard(input with { Role = "unrecognized" }));
    }

    /// <summary>Saving recognition bytes or an alias updates loaded AB inputs without reopening BIN paths.</summary>
    [Theory]
    [InlineData("active")]
    [InlineData("standard")]
    [InlineData("replace")]
    [InlineData("failure", 0xA6)]
    [InlineData("reload")]
    [InlineData("alias", 0xF2)]
    public async Task EventBufferFormatSaveReappliesLoadedAbInputsWithoutFileReload(string context, byte secondFormat = 0x97)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-config-reapply");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        bool changeAlias = context == "alias";
        if (changeAlias)
        {
            IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
            Assert.True((await configuration.SaveAsync([new("desay", "Old_vendor", [0x97, secondFormat])],
                TestContext.Current.CancellationToken)).Succeeded);
        }
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host,
            secondFormat: secondFormat, initializeConfiguration: !changeAlias);
        FirmwareSlotViewModel slot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
        FirmwareSlotViewModel slotB = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-b-input");
        Assert.Contains(slot.FirmwareFacts, fact => fact.Label == "Event Buffer Version" && fact.Value == "Auto Desay (0x97)");
        if (changeAlias)
        {
            Assert.Equal("Old vendor (0xF2)", Assert.Single(slotB.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel).Value);
        }
        File.Delete(workspace.PathFor("a.bin"));
        File.Delete(workspace.PathFor("b.bin"));
        if (context == "standard") { viewModel.Merge.SelectedMergeMode = ExperienceIds.StandardMerge; }
        if (context == "replace")
        {
            viewModel.ShowReplaceCommand.Execute(null);
            Assert.True(viewModel.Navigation.IsNavigationClearConfirmationOpen);
            viewModel.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            viewModel.WorkflowSession.SelectedIc = "NT51928";
            Assert.True(viewModel.IsReplaceVisible);
        }
        string selectedIc = viewModel.WorkflowSession.SelectedIc;
        string selectedMode = viewModel.Merge.SelectedMergeMode;
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        if (context == "reload")
        {
            IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
            Assert.True((await configuration.SaveAsync([new("desay", null, [])], TestContext.Current.CancellationToken)).Succeeded);
            await viewModel.Settings.ReloadEventBufferFormatCommand.ExecuteAsync(null);
        }
        else
        {
            if (changeAlias) { Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName = "My_vendor"; }
            else { Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Clear(); }
            if (context == "failure") { Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Add(0xA6); }
            await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        }
        if (context == "failure")
        {
            Assert.True(slot.BlocksBuild);
            MergeIssueProjection projection = viewModel.Merge.Issues.Projection;
            IssueListItem issue = Assert.Single(projection.Model!.Issues);
            Assert.Equal("AB_FORMAT_MISMATCH", issue.DetailLines[0]);
            Assert.Equal(2, issue.HexLocations.Count);
            issue.HexLocations[0].Open();
            Assert.Equal(new ByteRange(0x2220C, 1), projection.HexDialog!.Range);
            Assert.Same(slot.CurrentInspectionProjection!.Capture, projection.HexDialog.Capture);
            Assert.Null(slot.CurrentInspectionProjection!.AbMergeFacts!.EventBufferFormat);
            Assert.DoesNotContain(slot.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel);
            viewModel.SelectedLanguage = "Traditional Chinese";
            Assert.DoesNotContain(slot.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel);
            Assert.True(slot.BlocksBuild);
            Assert.Equal(viewModel.Text.EventBufferFormatReapplyFailedLabel, viewModel.Settings.EventBufferFormatStatus);
            Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
            Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Clear();
            await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
            Assert.False(slot.BlocksBuild);
            Assert.Empty(slot.CurrentInspectionProjection!.AuthoringCompilationIssues);
            Assert.Empty(slot.CurrentInspectionProjection.AuthoringCompilationFindings);
            Assert.False(projection.IsHexDialogOpen);
            Assert.DoesNotContain(projection.Model?.Issues ?? [], static item => item.DetailLines[0] == "AB_FORMAT_MISMATCH");
            Assert.Equal(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
            return;
        }
        if (context == "replace")
        {
            Assert.False(slot.HasFile);
            Assert.Null(slot.CurrentInspectionProjection);
            Assert.Equal(selectedIc, viewModel.WorkflowSession.SelectedIc);
            Assert.True(viewModel.IsReplaceVisible);
            return;
        }
        Assert.Equal("nt51950-ab-merge-maps",
            Assert.Single(slot.CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability!.Identity.MapVariant);
        Assert.False(slot.BlocksBuild);
        _ = Assert.NotNull(slot.CurrentInspectionProjection.InputSlotStatus!.AcceptedBytes);
        Assert.Contains(slot.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel &&
            fact.Value == "Auto Desay (0x97)");
        Assert.Equal(changeAlias ? "My_vendor" : "Common",
            slot.CurrentInspectionProjection.AbMergeFacts!.EventBufferFormat!.DisplayName);
        if (changeAlias)
        {
            Assert.False(slotB.BlocksBuild);
            Assert.Equal("My vendor (0xF2)", Assert.Single(slotB.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel).Value);
        }
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        Assert.Equal(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
        Assert.Equal(selectedIc, viewModel.WorkflowSession.SelectedIc);
        Assert.Equal(selectedMode, viewModel.Merge.SelectedMergeMode);
    }

    private static async Task<MainWindowViewModel> CreateLoadedFormatAbViewModelAsync(
        TempWorkspace workspace, CompositionHostServices host, IAbMergeAuthoring? authoring = null, byte secondFormat = 0x97,
        ICompositionExecution? execution = null, bool initializeConfiguration = true, ICompositionOutputNaming? outputNaming = null)
    {
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        if (initializeConfiguration)
        {
            Assert.True((await configuration.SaveAsync(configuration.CreateDefaultsDraft(), TestContext.Current.CancellationToken)).Succeeded);
        }
        PresentationHostServices services = PresentationTestHost.CreateServices(ApplicationVersionProvider.InformationalVersion,
            host, static general => general, authoring, execution, outputNaming);
        MainWindowViewModel viewModel = PresentationTestHost.PublishCanonicalCatalog(services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await viewModel.WorkflowSession.SetAbDummyDpModeAsync(true, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Merge.UseDummyDpForAbMerge);
        byte[] tp = new byte[0x37000];
        tp[0x22200] = 0x31;
        tp[0x22201] = 0xCE;
        tp[0x2220C] = 0x97;
        tp[0x36000] = 0x42;
        tp[0x36001] = 0xBD;
        tp[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x36FFC);
        string a = workspace.Write("a.bin", tp);
        tp[0x2220C] = secondFormat;
        string b = workspace.Write("b.bin", tp);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-a-input", a, TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-b-input", b, TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
        if (initializeConfiguration)
        {
            Assert.Equal("nt51950-ab-merge-maps", Assert.Single(slot.CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability!.Identity.MapVariant);
        }
        return viewModel;
    }

    /// <summary>Saving first-install Config must reevaluate already-read inputs without reopening their paths.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventBufferFormatFirstSaveReevaluatesInputsPreviouslyBlockedByMissingConfig(bool invalidConfig)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-first-config-save");
        if (invalidConfig) { _ = workspace.Write("format.json", "invalid"u8.ToArray()); }
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host, initializeConfiguration: false);
        FirmwareSlotViewModel slot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
        Assert.Equal(invalidConfig, slot.BlocksBuild);
        if (invalidConfig)
        {
            Assert.True(slot.CurrentInspectionProjection!.InputSlotStatus?.AcceptedBytes is null);
            Assert.Null(slot.InputInspectionSeverity);
            Assert.Equal("AB_FORMAT_CONFIGURATION_INVALID", Assert.Single(viewModel.Merge.BuildAvailability.Blockers).Code);
        }
        else { _ = Assert.NotNull(slot.CurrentInspectionProjection!.InputSlotStatus?.AcceptedBytes); }
        File.Delete(workspace.PathFor("a.bin"));
        File.Delete(workspace.PathFor("b.bin"));
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal(invalidConfig, viewModel.Settings.IsEventBufferFormatMissingOrInvalid);
        Assert.Equal(invalidConfig, viewModel.Settings.SaveEventBufferFormatCommand.CanExecute(null));
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.False(slot.BlocksBuild);
        Assert.Equal("nt51950-ab-merge-maps", Assert.Single(slot.CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability!.Identity.MapVariant);
        _ = Assert.NotNull(slot.CurrentInspectionProjection.InputSlotStatus!.AcceptedBytes);
    }

    /// <summary>Invalid configuration blocks once without blaming BINs; repair reuses captured sources even after deletion.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EventBufferFormatInvalidReloadShowsOneConfigurationBlockerAndRepairsRetainedInputs(bool initiallyInvalid, bool mismatchedRepair)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-config-blocker");
        if (initiallyInvalid) { _ = workspace.Write("format.json", "invalid"u8.ToArray()); }
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host,
            secondFormat: mismatchedRepair ? (byte)0xA6 : (byte)0x97, initializeConfiguration: !initiallyInvalid);
        File.Delete(workspace.PathFor("a.bin"));
        File.Delete(workspace.PathFor("b.bin"));
        _ = workspace.Write("format.json", "invalid"u8.ToArray());
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        await viewModel.Settings.ReloadEventBufferFormatCommand.ExecuteAsync(null);

        CapabilityActionBlocker blocker = Assert.Single(viewModel.Merge.BuildAvailability.Blockers);
        Assert.Equal(CapabilityReadinessDimension.Configuration, blocker.Dimension);
        Assert.Equal(CapabilityReadinessNextAction.ReviewConfiguration, blocker.NextAction);
        Assert.False(viewModel.Merge.CanBuildMerge);
        foreach (FirmwareSlotViewModel slot in viewModel.Merge.AbMergeSlots.Where(static slot => slot.HasFile))
        {
            Assert.True(slot.BlocksBuild);
            Assert.Null(slot.InputInspectionSeverity);
            Assert.True(slot.CurrentInspectionProjection!.InputSlotStatus!.AcceptedBytes is null);
            Assert.NotNull(slot.CurrentInspectionProjection.InputSlotStatus.CapturedSource);
        }
        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Contains("設定無效", viewModel.Text.FormatCapabilityActionBlocker(blocker), StringComparison.Ordinal);
        Assert.Contains("事件緩衝區格式", viewModel.Text.FormatCapabilityActionBlocker(blocker), StringComparison.Ordinal);
        Assert.All(viewModel.Merge.AbMergeSlots.Where(static slot => slot.HasFile), static slot => Assert.Null(slot.InputInspectionSeverity));

        if (mismatchedRepair)
        {
            EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
            row.RecognitionValues.Clear();
            row.RecognitionValues.Add(0xA6);
        }
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.DoesNotContain(viewModel.Merge.BuildAvailability.Blockers, static item => item.Dimension == CapabilityReadinessDimension.Configuration);
        if (mismatchedRepair)
        {
            Assert.False(viewModel.Merge.CanBuildMerge);
            Assert.Contains(viewModel.Merge.BuildAvailability.Blockers, static item => item.Dimension == CapabilityReadinessDimension.Input);
            Assert.All(viewModel.Merge.AbMergeSlots.Where(static slot => slot.HasFile), static slot =>
                Assert.Equal(FirmwareInputInspectionSeverity.Blocking, slot.InputInspectionSeverity));
            Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Clear();
            await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        }
        Assert.All(viewModel.Merge.AbMergeSlots.Where(static slot => slot.HasFile), static slot =>
        {
            Assert.False(slot.BlocksBuild);
            _ = Assert.NotNull(slot.CurrentInspectionProjection!.InputSlotStatus!.AcceptedBytes);
        });
    }

    /// <summary>Saving while a real execution result awaits UI publication must not reset that run or adopt a newer map into its report.</summary>
    [Fact]
    public async Task EventBufferFormatSavePreservesActiveRunUntilResultPublication()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-running-save");
        var environment = new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((NvtFwCombiner.Application.ExternalTools.IExternalProcessorEnvironmentLoader)environment)
            .LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices host = CompositionHostServices.Create(environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        var execution = new HeldAbResultPublication(host.CompositionExecution);
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host, execution: execution);
        Task running = viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);
        try
        {
            await execution.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            UiRunResultViewModel previous = viewModel.RunSession.LastRunResult;
            Assert.True(viewModel.RunSession.IsRunInProgress);
            viewModel.OpenSettingsCommand.Execute(null);
            Assert.True(viewModel.IsSettingsModalOpen);
            viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
            await viewModel.Settings.EventBufferFormatLoadTask;
            Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Clear();
            await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
            Assert.Equal(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
            Assert.True(viewModel.RunSession.IsRunInProgress);
            Assert.Same(previous, viewModel.RunSession.LastRunResult);
            FirmwareSlotViewModel slot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
            Assert.Equal("nt51950-ab-merge-maps", Assert.Single(slot.CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability!.Identity.MapVariant);
            Assert.Equal("nt51950-ab-merge-maps", execution.Result!.ResolvedCapability!.Identity.MapVariant);
            execution.Release.SetResult();
            await running;
            Assert.False(viewModel.RunSession.IsRunInProgress);
            Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        }
        finally
        {
            _ = execution.Release.TrySetResult();
            await running;
        }
    }

    private sealed class HeldAbResultPublication(ICompositionExecution inner) : ICompositionExecution
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CompositionRunResult? Result { get; private set; }

        public async ValueTask<CompositionRunOutcome> ExecuteAsync(AcceptedCompositionExecutionRequest request,
            CompositionRunProgressFeed progress, CancellationToken cancellationToken)
        {
            CompositionRunOutcome outcome = await inner.ExecuteAsync(request, progress, cancellationToken);
            Result = outcome as CompositionRunResult;
            Entered.SetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return outcome;
        }
    }

    /// <summary>Progress publication may trigger a reapply, but the queued run must keep its already accepted request.</summary>
    [Fact]
    public async Task EventBufferFormatRunCapturesReadinessBeforePublishingProgress()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-run-capture");
        var environment = new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((NvtFwCombiner.Application.ExternalTools.IExternalProcessorEnvironmentLoader)environment)
            .LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices host = CompositionHostServices.Create(environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int holdNext = 0;
        var authoring = new AbMergeAuthoringExperience(host.Compiler, host.Catalog, environment, async token =>
        {
            if (Interlocked.Exchange(ref holdNext, 0) == 1)
            {
                entered.SetResult();
                await resume.Task.WaitAsync(token);
            }
            return await host.GetEventBufferFormatConfigurationAsync(token);
        });
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host, authoring);
        Task<bool>? reapply = null;
        bool refreshStarted = false;
        viewModel.RunSession.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(CompositionRunPresentationViewModel.IsRunInProgress) &&
                viewModel.RunSession.IsRunInProgress && !refreshStarted)
            {
                refreshStarted = true;
                Volatile.Write(ref holdNext, 1);
                reapply = viewModel.Merge.ReapplyAbMergeConfigurationAsync();
            }
        };
        try
        {
            await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.True(entered.Task.IsCompleted);
            Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        }
        finally
        {
            _ = resume.TrySetResult();
            if (reapply is not null) { _ = await reapply; }
        }
    }

    /// <summary>Neither delayed success nor delayed failure may overwrite a more recently inspected file.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task EventBufferFormatDelayedSaveCannotOverwriteNewInput(bool oldFormatFails, bool preCompilation)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-config-race");
        var environment = new ExternalProcessorEnvironmentLoader();
        CompositionHostServices host = CompositionHostServices.Create(environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int holdNext = 0;
        var authoring = new AbMergeAuthoringExperience(host.Compiler, host.Catalog, environment, async token =>
        {
            if (Interlocked.Exchange(ref holdNext, 0) == 1)
            {
                entered.SetResult();
                await resume.Task.WaitAsync(token);
            }
            return await host.GetEventBufferFormatConfigurationAsync(token);
        });
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host, authoring,
            oldFormatFails ? (byte)0xA6 : (byte)0x97, initializeConfiguration: !preCompilation);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Clear();
        if (oldFormatFails) { Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues.Add(0xA6); }
        Volatile.Write(ref holdNext, 1);
        Task save = viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            FirmwareSlotViewModel pendingSlot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
            Assert.Null(pendingSlot.CurrentInspectionProjection!.AbMergeFacts!.EventBufferFormat);
            Assert.DoesNotContain(pendingSlot.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel);
            if (!preCompilation) { Assert.Contains(pendingSlot.FirmwareFacts, static fact => fact.Label == "TPA Version"); }
            byte[] replacement = await File.ReadAllBytesAsync(workspace.PathFor("b.bin"), TestContext.Current.CancellationToken);
            string replacementPath = workspace.Write("replacement-a.bin", replacement);
            await viewModel.WorkflowSession.SetSlotFileAsync("tp-a-input", replacementPath, TestContext.Current.CancellationToken);
            FirmwareSlotViewModel slot = viewModel.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
            FirmwareInspectionSnapshot accepted = slot.CurrentInspectionProjection!;
            Assert.False(slot.BlocksBuild);
            resume.SetResult();
            await save;
            Assert.Same(accepted, slot.CurrentInspectionProjection);
            Assert.Equal(replacementPath, slot.FilePath);
            Assert.False(slot.BlocksBuild);
            Assert.Empty(slot.CurrentInspectionProjection!.AuthoringCompilationIssues);
            Assert.Contains(slot.FirmwareFacts, fact => fact.Label == viewModel.Text.EventBufferVersionLabel);
        }
        finally
        {
            _ = resume.TrySetResult();
            await save;
        }
    }

    /// <summary>Runtime refresh errors do not undo persistence or become a false save failure after language changes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventBufferFormatRefreshFailureKeepsSavedConfigurationAndLocalizedStatus(bool throws)
    {
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], new EventBufferFormatStorage());
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        viewModel.Settings.ReapplyEventBufferFormatAsync = () => throws
            ? Task.FromException<bool>(new InvalidOperationException("refresh failed")) : Task.FromResult(false);
        Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName = "Saved alias";
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.Equal("Saved alias", Assert.Single(session.Current.Configuration!.Entries).AliasName);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        Assert.Equal(viewModel.Text.EventBufferFormatReapplyFailedLabel, viewModel.Settings.EventBufferFormatStatus);
        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Equal(viewModel.Text.EventBufferFormatReapplyFailedLabel, viewModel.Settings.EventBufferFormatStatus);
        Assert.NotEqual(viewModel.Text.EventBufferFormatSaveFailedLabel, viewModel.Settings.EventBufferFormatStatus);
        viewModel.Settings.ReapplyEventBufferFormatAsync = () => Task.FromResult(true);
        Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName = "Retry";
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.Equal(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
    }

    /// <summary>The editor adopts the exact publication used by reapply instead of retaining an earlier read.</summary>
    [Fact]
    public async Task EventBufferFormatReloadAdoptsPublicationChangedDuringReapply()
    {
        var storage = new EventBufferFormatStorage
        {
            Stored = new(new(1, "event-buffer-format", [new("desay", "Publication A", ["0x97"])]), new string('a', 64)),
        };
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal("Publication A", Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName);
        viewModel.Settings.ReapplyEventBufferFormatAsync = async () =>
        {
            storage.Stored = new(new(1, "event-buffer-format", [new("desay", "Publication B", ["0xA6"])]), new string('b', 64));
            _ = await session.ReloadAsync(TestContext.Current.CancellationToken);
            return true;
        };

        await viewModel.Settings.ReloadEventBufferFormatCommand.ExecuteAsync(null);

        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        Assert.Equal("Publication B", row.AliasName);
        Assert.Equal([0xA6], row.RecognitionValues);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        Assert.Equal(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
    }

    /// <summary>Deleting a different saved override resets editor and Discard baseline without losing saved provenance.</summary>
    [Fact]
    public async Task EventBufferFormatDeletedOverrideRestoresBuiltInEditorAndDiscardBaseline()
    {
        var storage = new EventBufferFormatStorage();
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97, 0xA6])], storage);
        Assert.True((await session.SaveAsync([new("desay", "Custom", [0x84])], TestContext.Current.CancellationToken)).Succeeded);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal("Custom", Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName);
        EventBufferFormatConfiguration saved = session.Current.LastSaved!;

        storage.Stored = null;
        await viewModel.Settings.ReloadEventBufferFormatCommand.ExecuteAsync(null);
        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        Assert.Equal([0x97, 0xA6], row.RecognitionValues);
        Assert.True(string.IsNullOrEmpty(row.AliasName));
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        row.AliasName = "Unsaved";
        viewModel.Settings.DiscardEventBufferFormatChangesCommand.Execute(null);
        row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        Assert.True(string.IsNullOrEmpty(row.AliasName));
        Assert.Equal([0x97, 0xA6], row.RecognitionValues);
        Assert.True(session.Current.UsesBuiltInDefaults);
        Assert.Same(saved, session.Current.LastSaved);
        Assert.Null(storage.Stored);
        Assert.True(viewModel.Settings.UsesEventBufferFormatBuiltInDefaults);
        Assert.Empty(viewModel.Settings.EventBufferFormatStatus);
    }

    /// <summary>Missing configuration opens independent defaults, then saves only through the typed session.</summary>
    [Fact]
    public async Task EventBufferFormatUsesDraftDefaultsAndPreservesUnsavedCloseConfirmation()
    {
        var storage = new EventBufferFormatStorage();
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay"), new("other", "Other")], [new("desay", null, [0x97, 0xA6])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);

        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;

        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        Assert.Equal("desay", row.UniqueId);
        Assert.Equal([0x97, 0xA6], row.RecognitionValues);
        Assert.False(viewModel.Settings.IsEventBufferFormatMissingOrInvalid);
        Assert.False(viewModel.Settings.CanSaveEventBufferFormat);
        Assert.True(session.Current.UsesBuiltInDefaults);
        Assert.True(viewModel.Settings.UsesEventBufferFormatBuiltInDefaults);
        Assert.Empty(viewModel.Settings.EventBufferFormatStatus);

        row.AliasName = "Desk display";
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);

        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, session.Current.Status);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        Assert.Equal("Desk display", Assert.Single(session.Current.Configuration!.Entries).AliasName);

        row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.SelectedIdentity = row.IdentityChoices.Single(identity => identity.UniqueId == "other");
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.Equal("other", Assert.Single(session.Current.Configuration!.Entries).UniqueId);

        row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.AliasName = "Pending alias";
        viewModel.CloseSettingsCommand.Execute(null);

        Assert.True(viewModel.IsSettingsModalOpen);
        Assert.True(viewModel.Settings.IsEventBufferFormatCloseConfirmationOpen);
        viewModel.Settings.ConfirmEventBufferFormatCloseCommand.Execute(null);
        Assert.False(viewModel.IsSettingsModalOpen);
        Assert.Equal("Desk display", Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName);
    }

    /// <summary>Does not turn a valid empty saved configuration into unrequested catalog entries.</summary>
    [Fact]
    public async Task EventBufferFormatRetainsAnAdmittedEmptySavedDraftWithoutExpandingTheCatalog()
    {
        var storage = new EventBufferFormatStorage
        {
            Stored = new EventBufferFormatStoredConfiguration(
                new EventBufferFormatConfigurationDocument(1, "event-buffer-format", []), "empty-draft"),
        };
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);

        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;

        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, session.Current.Status);
        Assert.Empty(viewModel.Settings.EventBufferFormatRows);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
    }

    /// <summary>A rejected write leaves both the editor draft and its prior admitted publication intact.</summary>
    [Fact]
    public async Task EventBufferFormatSaveFailureRetainsDraftAndReportsTheTypedPersistenceFailure()
    {
        var storage = new EventBufferFormatStorage
        {
            Stored = new EventBufferFormatStoredConfiguration(
                new EventBufferFormatConfigurationDocument(1, "event-buffer-format",
                    [new("desay", "Saved", ["0x97"])]), "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"),
            WriteError = new IOException("disk unavailable"),
        };
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);

        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.AliasName = "Unsaved";
        int refreshCalls = 0;
        viewModel.Settings.ReapplyEventBufferFormatAsync = () => { refreshCalls++; return Task.FromResult(true); };

        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);

        Assert.Equal("Saved", Assert.Single(session.Current.Configuration!.Entries).AliasName);
        Assert.Equal(0, refreshCalls);
        Assert.Equal("Unsaved", Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName);
        Assert.Equal(viewModel.Text.EventBufferFormatSaveFailedLabel, viewModel.Settings.EventBufferFormatStatus);

        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Equal(viewModel.Text.EventBufferFormatSaveFailedLabel, viewModel.Settings.EventBufferFormatStatus);
        Assert.NotEqual(viewModel.Text.EventBufferFormatSavedLabel, viewModel.Settings.EventBufferFormatStatus);
    }

    /// <summary>Save serialisation blocks destructive commands and leaves lexical versus semantic validation distinct.</summary>
    [Fact]
    public async Task EventBufferFormatSaveBusyAndValueFeedbackAreGuarded()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var storage = new EventBufferFormatStorage { WriteHold = hold };
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);

        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.RecognitionValueDraft = "wrong";
        row.AddRecognitionValueCommand.Execute(null);
        Assert.Equal("The recognition value is not hexadecimal.\nRead: wrong; required: a hexadecimal byte\nEnter a value such as 0x97.", row.RecognitionValueValidationMessage);

        row.AliasName = "pending";
        Task save = viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        await Task.Yield();

        try
        {
            Assert.True(viewModel.Settings.IsEventBufferFormatBusy);
            Assert.False(viewModel.Settings.CanRestoreEventBufferFormat);
            Assert.False(viewModel.Settings.CanDiscardEventBufferFormat);
            Assert.False(viewModel.Settings.RequestSettingsClose());
            viewModel.Settings.RestoreEventBufferFormatDefaultsCommand.Execute(null);
            Assert.Equal([0x97], row.RecognitionValues);
            Assert.Equal("pending", row.AliasName);
        }
        finally
        {
            hold.SetResult();
        }
        await save;

        row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
        row.BeginAddRecognitionValueCommand.Execute(null);
        row.RecognitionValueDraft = "0x97";
        row.AddRecognitionValueCommand.Execute(null);
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);

        Assert.Contains("0x97", viewModel.Settings.EventBufferFormatStatus, StringComparison.Ordinal);
    }

    /// <summary>Discarding or restoring a rejected draft removes the rejection of that draft.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DroppingARejectedDraftDropsItsError(bool restoreDefaults)
    {
        var storage = new EventBufferFormatStorage();
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay"), new("other", "Other")],
            [new("desay", null, [0x97]), new("other", null, [0x98])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        string before = viewModel.Settings.EventBufferFormatStatus;
        EventBufferFormatDraftRowViewModel row = viewModel.Settings.EventBufferFormatRows[1];
        row.BeginAddRecognitionValueCommand.Execute(null);
        row.RecognitionValueDraft = "0x97";
        row.AddRecognitionValueCommand.Execute(null);
        await viewModel.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.NotEqual(before, viewModel.Settings.EventBufferFormatStatus);

        (restoreDefaults ? viewModel.Settings.RestoreEventBufferFormatDefaultsCommand
            : viewModel.Settings.DiscardEventBufferFormatChangesCommand).Execute(null);

        Assert.Equal(before, viewModel.Settings.EventBufferFormatStatus);
        viewModel.SelectedLanguage = "Traditional Chinese";
        viewModel.SelectedLanguage = "English";
        Assert.Equal(before, viewModel.Settings.EventBufferFormatStatus);
    }

    /// <summary>A missing entry uses its one-based position or names the entire missing list.</summary>
    [Theory]
    [InlineData(EventBufferFormatConfigurationIssueCode.MissingEntry, 2, "3", "3")]
    [InlineData(EventBufferFormatConfigurationIssueCode.MissingEntries, -1, "All", "全部")]
    public void MissingFormatEntriesIdentifyWhatToRestore(
        EventBufferFormatConfigurationIssueCode code, int index, string english, string chinese)
    {
        EventBufferFormatConfigurationIssue[] issues = [new(code, index)];
        Assert.Equal($"Event Buffer Format entries are missing.\nEntry: {english}\nSelect Restore defaults.",
            ShellTextResources.Neutral.FormatEventBufferFormatIssues(issues));
        Assert.Equal($"缺少事件緩衝區格式項目。\n項目：{chinese}\n請按「還原預設值」。",
            ShellTextResources.For(ShellLanguage.ChineseTraditional).FormatEventBufferFormatIssues(issues));
    }

    /// <summary>Reload failures remain actionable and localized without activating recovery defaults.</summary>
    [Theory]
    [InlineData(EventBufferFormatConfigurationFailure.InvalidValues, "assigned to multiple identities", "多個識別項")]
    [InlineData(EventBufferFormatConfigurationFailure.ScopeMismatch, "different settings group.\nFile: event-buffer-format.v1.json", "其他設定群組。\n檔案：event-buffer-format.v1.json")]
    [InlineData(EventBufferFormatConfigurationFailure.ReadFailed, "could not be read", "無法讀取")]
    public async Task EventBufferFormatReloadPreservesSpecificFailureAcrossLanguageChange(
        EventBufferFormatConfigurationFailure failure, string englishDetail, string chineseDetail)
    {
        var storage = new EventBufferFormatStorage
        {
            Stored = new(new(1, failure == EventBufferFormatConfigurationFailure.ScopeMismatch ? "foreign-scope" : "event-buffer-format",
                [new("desay", null, ["0x97"]), new("other", null, ["0x97"])]), new string('b', 64)),
            ReadError = failure == EventBufferFormatConfigurationFailure.ReadFailed ? new IOException("unreadable") : null,
        };
        using var session = new EventBufferFormatConfigurationSession(
            "event-buffer-format", [new("desay", "Desay"), new("other", "Other")], [new("desay", null, [0x97])], storage);
        MainWindowViewModel viewModel = CreateEventBufferFormatViewModel(session);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal(EventBufferFormatConfigurationStatus.Invalid, session.Current.Status);
        Assert.Null(session.Current.Configuration);
        Assert.False(viewModel.Settings.UsesEventBufferFormatBuiltInDefaults);
        Assert.True(viewModel.Settings.SaveEventBufferFormatCommand.CanExecute(null));
        Assert.Contains(englishDetail, viewModel.Settings.EventBufferFormatStatus, StringComparison.Ordinal);
        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Contains(chineseDetail, viewModel.Settings.EventBufferFormatStatus, StringComparison.Ordinal);
        Assert.Equal([0x97], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
    }

    private static MainWindowViewModel CreateEventBufferFormatViewModel(
        IEventBufferFormatConfigurationSession session)
    {
        PresentationHostServices original = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion);
        var services = new PresentationHostServices(
            original.Composition,
            original.FileReveal,
            original.SupportMatrix,
            original.SystemInformation,
            original.SystemDiagnosticsExporter,
            original.RawBinaryEditorFileSessions,
            original.CanonicalCatalogLoader,
            original.ExternalEnvironmentLoader,
            original.LocalFiles,
            original.LocalStateDirectory,
            versionManagement: null,
            managedApplicationStartup: null,
            stableLauncherHandoff: null,
            eventBufferFormatConfigurationSessionFactory: _ => Task.FromResult(session));
        MainWindowViewModel viewModel = ShellViewModelFactory.Create(services, ShellLanguage.English);
        return PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
    }

    private sealed class EventBufferFormatStorage : IEventBufferFormatConfigurationStorage
    {
        internal EventBufferFormatStoredConfiguration? Stored { get; set; }
        internal Exception? WriteError { get; set; }
        internal Exception? ReadError { get; set; }
        internal TaskCompletionSource? WriteHold { get; set; }
        internal TaskCompletionSource? ReadHold { get; set; }

        public async ValueTask<EventBufferFormatStoredConfiguration?> ReadAsync(CancellationToken cancellationToken)
        {
            if (ReadHold is { } hold)
            {
                await hold.Task.WaitAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            return ReadError is { } error ? throw error : Stored;
        }

        public async ValueTask<string> WriteAsync(
            EventBufferFormatConfigurationDocument document,
            CancellationToken cancellationToken)
        {
            if (WriteHold is { } hold)
            {
                await hold.Task.WaitAsync(cancellationToken);
            }

            if (WriteError is { } error)
            {
                throw error;
            }

            cancellationToken.ThrowIfCancellationRequested();
            Stored = new EventBufferFormatStoredConfiguration(document, new string('a', 64));
            return Stored.SourceSha256;
        }
    }
}
