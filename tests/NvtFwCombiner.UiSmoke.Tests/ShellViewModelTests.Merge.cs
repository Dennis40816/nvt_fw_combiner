using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises Merge workflow selection, readiness and input state.</summary>
public sealed partial class MergeWorkflowTests
{
    /// <summary>The approved unavailable AB hint retains the selected IC and directs workflow selection.</summary>
    [Fact]
    public void AbMergeUnavailableReadinessDirectsToWorkflowSelection()
    {
        MainWindowViewModel english = PresentationTestHost.CreateViewModel();
        MainWindowViewModel traditionalChinese = PresentationTestHost.CreateViewModel(ShellLanguage.ChineseTraditional);

        string englishHint = english.Text.GetAbMergeReadinessStatus("NT51917", false, 0, [], 0, 0);
        string traditionalChineseHint = traditionalChinese.Text.GetAbMergeReadinessStatus("NT51917", false, 0, [], 0, 0);

        Assert.Equal("AB Code is unavailable for this IC; select another IC or workflow." + Environment.NewLine + "NT51917", englishHint);
        Assert.Equal("此 IC 無法使用 AB Code，請選擇其他 IC 或工作流程。" + Environment.NewLine + "NT51917", traditionalChineseHint);
    }

    /// <summary>Verifies Normal Merge hides IC Number while preserving row layout space.</summary>
    [Fact]
    public void NormalMergeHidesNumberSelectorButKeepsPlaceholder()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.ShowMergeCommand.Execute(null);

        Assert.True(viewModel.IsMergeVisible);
        Assert.True(viewModel.IsDeviceContextVisible);
        Assert.True(viewModel.Merge.IsNormalMergeModeSelected);
        Assert.Equal(
            [ExperienceIds.StandardMerge, ExperienceIds.AbMerge, ExperienceIds.GeneralMerge],
            viewModel.Merge.MergeModeChoices);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Equal("NT51950: refresh profile, slots, validation", viewModel.WorkflowSession.DeviceContextStatus);

        viewModel.ShowReplaceCommand.Execute(null);

        Assert.True(viewModel.IsReplaceVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Equal("NT51950 / single: refresh profile, slots, validation", viewModel.WorkflowSession.DeviceContextStatus);
    }

    /// <summary>NT51925 opens Standard authoring while missing inputs and candidate evidence remain visible.</summary>
    [Theory]
    [InlineData("English")]
    [InlineData("ChineseTraditional")]
    public void Nt51925StandardMergeSelectionOpensUnverifiedCandidate(string language)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(Enum.Parse<ShellLanguage>(language));
        viewModel.ShowMergeCommand.Execute(null);

        viewModel.WorkflowSession.SelectedIc = "NT51925";

        Assert.Equal("NT51925", viewModel.WorkflowSession.SelectedIc);
        Assert.Equal(ExperienceIds.StandardMerge, viewModel.Merge.SelectedMergeMode);
        Assert.Contains("NT51925", viewModel.WorkflowSession.IcChoices);
        Assert.Equal("NT51925",
            viewModel.WorkflowSession.GetWorkflowPageIc(WorkflowInspectionOwner.Merge));
        Assert.False(viewModel.Merge.CanBuildMerge);
        Assert.False(viewModel.Merge.BuildMergeCommand.CanExecute(null));
        Assert.Contains(TestProjection.GetStandardMergeProfileSummaries(),
            static profile => profile.IcId == "NT51925");
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.True(TestProjection.GetSelectorPublication().IsWorkflowAuthorable(
            "NT51925", ExperienceIds.StandardMerge));
        Assert.True(TestProjection.GetSelectorPublication().IsWorkflowAuthorable(
            "NT51925", ExperienceIds.CtrlRamReplace));
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.SupportMatrix);
        SupportMatrixIcRowViewModel candidate = Assert.Single(
            viewModel.Settings.SupportMatrix.IcRows, static row => row.IcId == "NT51925");
        Assert.Equal(SupportMatrixCellStatus.ContractOnly,
            candidate.Cells.Single(static cell => cell.WorkflowLabel == "Standard Merge").Status);
        SupportMatrixRowViewModel standard = Assert.Single(
            viewModel.Settings.SupportMatrix.Rows,
            static row => row.IcId == "NT51925" && row.WorkflowId == ExperienceIds.StandardMerge);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, standard.EvidenceStatus);
        // Profile promotion blockers stay in the profile; the matrix lists only route blockers.
        Assert.False(standard.HasBlocker);
    }

    /// <summary>Every admitted Standard Merge profile keeps IC Number out of its authoring context.</summary>
    [Fact]
    public void EverySupportedStandardMergeHidesNumberSelector()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.ShowMergeCommand.Execute(null);

        foreach (CapabilityProfileSummary profile in
            TestProjection.GetStandardMergeProfileSummaries())
        {
            viewModel.WorkflowSession.SelectedIc = profile.IcId;

            Assert.True(viewModel.Merge.IsNormalMergeModeSelected, profile.IcId);
            Assert.True(viewModel.Merge.IsStandardMergeSupported, profile.IcId);
            Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible, profile.IcId);
            Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible, profile.IcId);
        }
    }

    /// <summary>AB Code is available for all function-open profiles and Home exposes only those ICs.</summary>
    [Fact]
    public void AbMergeExposureAndHomeContextContainAllFunctionOpenProfiles()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Assert.Contains(ExperienceIds.AbMerge, viewModel.Merge.MergeModeChoices);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        Assert.Contains(ExperienceIds.AbMerge, viewModel.Merge.MergeModeChoices);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        Assert.Contains(ExperienceIds.AbMerge, viewModel.Merge.MergeModeChoices);
        viewModel.WorkflowSession.SelectedIc = "NT51951";
        Assert.Contains(ExperienceIds.AbMerge, viewModel.Merge.MergeModeChoices);

        viewModel.BeginAbMergeFromHomeCommand.Execute(null);

        Assert.True(viewModel.WorkflowSession.IsWorkflowContextModalOpen);
        Assert.Equal(
            ["NT51919", "NT51929", "NT51932", "NT51950", "NT51951"],
            viewModel.WorkflowSession.WorkflowContextSetup.IcChoices);
        Assert.Equal("NT51951", viewModel.WorkflowSession.WorkflowContextSetup.SelectedIc);

        viewModel.WorkflowSession.WorkflowContextSetup.SelectedIc = "NT51929";
        viewModel.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);

        Assert.True(viewModel.IsMergeVisible);
        Assert.True(viewModel.Merge.IsAbCodeMergeModeSelected);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Equal("NT51929", viewModel.WorkflowSession.SelectedIc);
        Assert.Equal(
            ["NT51919", "NT51929", "NT51932", "NT51950", "NT51951"],
            viewModel.WorkflowSession.IcChoices);
        Assert.Equal(
            [
                CompositionAddressSpaceIds.DpAbInput,
                CompositionAddressSpaceIds.TpAInput,
                CompositionAddressSpaceIds.TpBInput,
            ],
            viewModel.Merge.MergeSlots.Select(static slot => slot.SlotId));
    }

    /// <summary>IC Number selects topology but cannot invent an output layout before format discovery.</summary>
    [Fact]
    public void Nt51950AbMergeSelectsSingleOrCascadeTopology()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        Assert.True(viewModel.Merge.HasAbMergeTopologyChoices);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Equal(
            ["single", "cascade"],
            viewModel.Merge.AbMergeTopologyChoices.Select(static choice => choice.Token));
        Assert.Equal(
            ["single", "cascade"],
            viewModel.WorkflowSession.NumberSelectionChoices.Select(static choice => choice.Token));
        Assert.Equal("single", viewModel.WorkflowSession.SelectedNumber);
        Assert.Equal(viewModel.Text.NotAvailableLabel, Assert.Single(viewModel.Merge.OutputLayout.Current.Rows).RangeLabel);

        viewModel.WorkflowSession.SelectedNumber = "cascade";

        Assert.Equal("cascade", viewModel.WorkflowSession.SelectedNumber);
        Assert.Equal(viewModel.Text.NotAvailableLabel, Assert.Single(viewModel.Merge.OutputLayout.Current.Rows).RangeLabel);

        viewModel.WorkflowSession.SelectedIc = "NT51951";
        Assert.True(viewModel.Merge.IsAbMergeSupported);
        Assert.False(viewModel.Merge.HasAbMergeTopologyChoices);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Empty(viewModel.WorkflowSession.NumberSelectionChoices);
        Assert.Equal(string.Empty, viewModel.WorkflowSession.SelectedNumber);
        Assert.Null(viewModel.WorkflowSession.SelectedNumberChoice);
        Assert.Equal(
            [
                CompositionAddressSpaceIds.DpAbInput,
                CompositionAddressSpaceIds.TpAInput,
                CompositionAddressSpaceIds.TpBInput,
                CompositionAddressSpaceIds.LdcInput,
            ],
            viewModel.Merge.MergeSlots.Select(static slot => slot.SlotId));

        viewModel.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;

        // NT51925 participates in Standard and CtrlRAM selectors as an unverified candidate.
        Assert.Equal(TestProjection.GetIcIds(),
            viewModel.WorkflowSession.IcChoices);
    }

    /// <summary>A nonstandard DP_AB size extends output coverage while processor effects remain on TPB.</summary>
    [Fact]
    public async Task Nt51950AbMemoryShowsCompleteNonstandardDpLength()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-memory");
        string dpPath = workspace.Write("dp-ab-90000.bin", new byte[0x90000]);
        MainWindowViewModel viewModel = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        await LoadFormatMemoryTpPairAsync(viewModel, workspace, 0x84, 1);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            dpPath,
            TestContext.Current.CancellationToken);

        Assert.Equal("0x00000-0x8FFFF (len 0x90000)", viewModel.Merge.OutputLayout.Current.RangeLabel);
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row => row.AfterSource == "DP AB");
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row => row.AfterSource == "TPA");
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row => row.AfterSource == "TPB");
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row =>
            row.AfterSource == "TPB" && row.ActionLabel == "Transform + Overlay");
        IReadOnlyList<string> sourceLabels =
        [
            .. viewModel.Merge.OutputLayout.Current.CoverageSegments
                .Select(static segment => segment.SourceLabel)
                .Distinct(StringComparer.Ordinal),
        ];
        Assert.Contains("DP AB", sourceLabels);
        Assert.Contains("TPA", sourceLabels);
        Assert.Contains("TPB", sourceLabels);
        Assert.DoesNotContain(viewModel.Merge.OutputLayout.Current.Rows, static row =>
            row.RangeLabel.Contains("Staging", StringComparison.OrdinalIgnoreCase));
        FirmwareSlotViewModel dpSlot = viewModel.Merge.MergeSlots.Single(static slot =>
            slot.SlotId == CompositionAddressSpaceIds.DpAbInput);
        Assert.False(dpSlot.BlocksBuild);
        Assert.DoesNotContain("DP_NONSTANDARD_SIZE_WARNING", dpSlot.InputInspectionStatus, StringComparison.Ordinal);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", dpSlot.IssueCard!.DiagnosticCode);
    }

    /// <summary>After primary discovery, each published format/topology projects its actual compiled capacity.</summary>
    [Theory]
    [InlineData("NT51950", 0x84, 1, 0x80000, "0x00000-0x7FFFF (len 0x80000)")]
    [InlineData("NT51950", 0x84, 2, 0x100000, "0x00000-0xFFFFF (len 0x100000)")]
    [InlineData("NT51950", 0x97, 1, 0x80000, "0x00000-0x7FFFF (len 0x80000)")]
    [InlineData("NT51950", 0xA6, 2, 0x100000, "0x00000-0xFFFFF (len 0x100000)")]
    [InlineData("NT51951", 0x84, 1, 0x100000, "0x00000-0xFFFFF (len 0x100000)")]
    [InlineData("NT51951", 0x97, 1, 0x100000, "0x00000-0xFFFFF (len 0x100000)")]
    public async Task AbMemoryCapacityComesFromDetectedFormat(string icId, byte format, byte count, int dpLength, string range)
    {
        using var workspace = TempWorkspace.Create("ab-memory-format-capacity");
        MainWindowViewModel viewModel = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = icId;
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        if (icId == "NT51950")
        {
            viewModel.WorkflowSession.SelectedNumber = count == 1 ? "single" : "cascade";
        }
        Assert.Equal(viewModel.Text.NotAvailableLabel, Assert.Single(viewModel.Merge.OutputLayout.Current.Rows).RangeLabel);
        await viewModel.WorkflowSession.SetSlotFileAsync("dp-ab-input", workspace.Write("dp.bin", new byte[dpLength]), TestContext.Current.CancellationToken);
        Assert.Equal(viewModel.Text.NotAvailableLabel, Assert.Single(viewModel.Merge.OutputLayout.Current.Rows).RangeLabel);
        await LoadFormatMemoryTpPairAsync(viewModel, workspace, format, count);
        Assert.Equal(range, viewModel.Merge.OutputLayout.Current.RangeLabel);
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, static row => row.AfterSource == "TPA");
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, static row => row.AfterSource == "TPB");
    }

    private static async Task LoadFormatMemoryTpPairAsync(MainWindowViewModel viewModel, TempWorkspace workspace,
        byte format, byte count)
    {
        byte[] tp = CreateUiAbFormatTpImage(format, count);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("a.bin", tp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("b.bin", tp), TestContext.Current.CancellationToken);
    }

    /// <summary>AB inputs publish independent versions and typed health before Preview becomes available.</summary>
    [Fact]
    public async Task AbMergeInputsInspectOnLoadAndPreviewThroughSharedRuntime()
    {
        const int dpLength = 0x80000;
        const int tpLength = 0x40000;
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-load");
        byte[] dp = new byte[dpLength];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, tpLength, major: 0x07, minor: 0x08, jira: 0x456);
        string dpPath = workspace.Write("dp-ab.bin", dp);
        string tpAPath = workspace.Write("tp-a.bin", CreateUiAbTpImage(
            0x81, 0x00, commonFwMajor: 1, commonFwMinor: 4, commonFwAdditional: 1, projectId: 0x5102));
        string tpBPath = workspace.Write("tp-b.bin", CreateUiAbTpImage(
            0x82, 0x03, commonFwMajor: 2, commonFwMinor: 0, commonFwAdditional: 0, projectId: 0x6A5C));
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        Assert.False(viewModel.Merge.CanBuildMerge);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            dpPath,
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            tpAPath,
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpBInput,
            tpBPath,
            TestContext.Current.CancellationToken);

        Assert.All(viewModel.Merge.MergeSlots, static slot =>
        {
            Assert.Equal(FirmwareInputInspectionSeverity.Valid, slot.InputInspectionSeverity);
            Assert.False(slot.BlocksBuild);
            Assert.False(slot.IsInputInspectionPending);
        });
        FirmwareSlotViewModel dpSlot = viewModel.Merge.MergeSlots.Single(
            static slot => slot.SlotId == CompositionAddressSpaceIds.DpAbInput);
        Assert.Equal(["DP1 Version", "DP1 Jira Index", "DP2 Version", "DP2 Jira Index"],
            dpSlot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.Equal(["D06-05", "AUTO_PRJ-291", "D07-08", "AUTO_PRJ-1110"],
            dpSlot.FirmwareFacts.Select(static fact => fact.Value));
        FirmwareSlotViewModel tpASlot = viewModel.Merge.MergeSlots.Single(
            static slot => slot.SlotId == CompositionAddressSpaceIds.TpAInput);
        Assert.Contains(
            tpASlot.FirmwareFacts,
            static fact => fact.Label == "TPA Version" && fact.Value == "T81-00");
        Assert.Contains(tpASlot.FirmwareFacts, static fact => fact.Label == "Common FW Version" && fact.Value == "1.4.1");
        Assert.Contains(tpASlot.FirmwareFacts, static fact => fact.Label == "PID" && fact.Value == "0x5102");
        Assert.DoesNotContain(tpASlot.FirmwareFacts, static fact => fact.Label == "TP Version");
        FirmwareSlotViewModel tpBSlot = viewModel.Merge.MergeSlots.Single(
            static slot => slot.SlotId == CompositionAddressSpaceIds.TpBInput);
        Assert.Contains(
            tpBSlot.FirmwareFacts,
            static fact => fact.Label == "TPB Version" && fact.Value == "T82-03");
        Assert.Contains(tpBSlot.FirmwareFacts, static fact => fact.Label == "Common FW Version" && fact.Value == "2.0.0");
        Assert.Contains(tpBSlot.FirmwareFacts, static fact => fact.Label == "PID" && fact.Value == "0x6A5C");
        Assert.DoesNotContain(tpBSlot.FirmwareFacts, static fact => fact.Label == "TP Version");
        Assert.True(viewModel.Merge.CanBuildMerge);
        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));

        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        string suggestedOutputName = viewModel.OutputDelivery.OutputFileName;
        Assert.Matches(
            "^NT51929_FlashCode_A_D0605T8100_B_D0708T8203_[0-9]{8}\\.bin$",
            suggestedOutputName);
        Assert.DoesNotContain("D06-05", suggestedOutputName, StringComparison.Ordinal);
        Assert.True(viewModel.OutputDelivery.OffersAdditionalDelivery);
        string automaticOutputPath = workspace.PathFor(suggestedOutputName);
        string automaticAFlashCodeOutputPath = workspace.PathFor(
            viewModel.OutputDelivery.AdditionalSuggestedFileName);
        viewModel.OutputDelivery.CancelCommand.Execute(null);

        WriteUiAbCmi(dp, 0, major: 0x0A, minor: 0x01, jira: 0x123);
        await File.WriteAllBytesAsync(dpPath, dp, TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            dpPath,
            TestContext.Current.CancellationToken);
        // Confirm with the names suggested before the DP change: execution must replace stale automatic names.
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        viewModel.OutputDelivery.SetBundleEnabled(false);
        viewModel.OutputDelivery.SetAdditionalDeliveryEnabled(true);
        await viewModel.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(
            OutputTarget.FromPath(automaticOutputPath, usesAutomaticName: true),
            OutputTarget.FromPath(automaticAFlashCodeOutputPath, usesAutomaticName: true)));
        Assert.False(viewModel.OutputDelivery.IsOpen, viewModel.OutputDelivery.ValidationMessage);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.NotEqual(automaticOutputPath, viewModel.RunSession.LastRunResult.Output);
        Assert.Matches(
            "^NT51929_FlashCode_A_D0A01T8100_B_D0708T8203_[0-9]{8}\\.bin$",
            Path.GetFileName(viewModel.RunSession.LastRunResult.Output));
        Assert.True(File.Exists(viewModel.RunSession.LastRunResult.Output));
        using (var report = JsonDocument.Parse(viewModel.Reports.LoadedReportJson))
        {
            JsonElement naming = report.RootElement.GetProperty("OutputNaming");
            Assert.False(naming.GetProperty("IsExplicitOverride").GetBoolean());
            Assert.Equal(
                Path.GetFileName(viewModel.RunSession.LastRunResult.Output),
                naming.GetProperty("ActualFileName").GetString());
            Assert.Equal(
                Path.GetFileName(viewModel.RunSession.LastRunResult.Output),
                naming.GetProperty("AutomaticFileName").GetString());
            JsonElement aFlashCodeDelivery = Assert.Single(
                report.RootElement.GetProperty("DeliveryArtifacts").EnumerateArray());
            Assert.Matches(
                "^NT51929_FlashCode_D0A01T8100_[0-9]{8}\\.bin$",
                aFlashCodeDelivery.GetProperty("FileName").GetString());
            Assert.True(File.Exists(Path.Combine(
                workspace.Root,
                aFlashCodeDelivery.GetProperty("FileName").GetString()!)));
        }

        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.True(viewModel.Reports.HasLoadedReport);
    }

    /// <summary>A short AB source blocks while a source-view TP tail remains non-blocking.</summary>
    [Fact]
    public async Task AbMergeLoadHealthDistinguishesBlockingAndCoveredTail()
    {
        const int dpLength = 0x80000;
        const int tpLength = 0x40000;
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-health");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            workspace.Write("dp-short.bin", new byte[dpLength - 1]),
            TestContext.Current.CancellationToken);
        FirmwareSlotViewModel dpSlot = viewModel.Merge.MergeSlots.Single(
            static slot => slot.SlotId == CompositionAddressSpaceIds.DpAbInput);
        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, dpSlot.InputInspectionSeverity);
        Assert.True(dpSlot.BlocksBuild);
        Assert.NotEmpty(dpSlot.InputInspectionStatus);
        Assert.DoesNotContain(dpSlot.InputIssueStatus!.InspectionIssueCode!, dpSlot.InputInspectionStatus, StringComparison.Ordinal);

        byte[] tpWithTail = CreateUiAbTpImage(
            0x81, 0x00, commonFwMajor: 1, commonFwMinor: 4,
            commonFwAdditional: 1, projectId: 0x5102);
        Array.Resize(ref tpWithTail, tpLength + 1);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            workspace.Write("tp-tail.bin", tpWithTail),
            TestContext.Current.CancellationToken);
        FirmwareSlotViewModel tpSlot = viewModel.Merge.MergeSlots.Single(
            static slot => slot.SlotId == CompositionAddressSpaceIds.TpAInput);
        Assert.Equal(FirmwareInputInspectionSeverity.Valid, tpSlot.InputInspectionSeverity);
        Assert.False(tpSlot.BlocksBuild);
        Assert.DoesNotContain("warning", tpSlot.InputInspectionStatus, StringComparison.OrdinalIgnoreCase);
        Assert.False(viewModel.Merge.CanBuildMerge);
    }

    /// <summary>Verifies Customized Merge uses its own mapping editor state and hides IC Number context.</summary>
    [Fact]
    public void GeneralMergeUsesEditableMappingsAndOwnOutputLength()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.ShowMergeCommand.Execute(null);
        viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;

        Assert.True(viewModel.Merge.IsGeneralMergeModeSelected);
        Assert.False(viewModel.Merge.IsNormalMergeModeSelected);
        Assert.True(viewModel.IsDeviceContextVisible);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
        Assert.Equal("NT51950: refresh profile, slots, validation", viewModel.WorkflowSession.DeviceContextStatus);
        Assert.Equal("0x100000", viewModel.Merge.GeneralMergeOutputLength);
        Assert.Equal("0xFF", viewModel.Merge.GeneralMergeOutputFillByte);
        Assert.Equal("Waiting for source mapping", viewModel.Merge.OutputLayout.Current.RangeLabel);
        MemoryMapRowViewModel pendingMapping = Assert.Single(viewModel.Merge.OutputLayout.Current.Rows);
        Assert.Equal("Waiting for source mapping", pendingMapping.AfterSource);
        Assert.Contains("source BIN", pendingMapping.Detail, StringComparison.Ordinal);
        Assert.Equal("Merge", viewModel.Merge.MergePreview.Title);
        var localizedProperties = new List<string?>();
        viewModel.Merge.PropertyChanged += (_, args) => localizedProperties.Add(args.PropertyName);
        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Contains(nameof(viewModel.Merge.MergePreview), localizedProperties);
        Assert.Equal("合併", viewModel.Merge.MergePreview.Title);
        pendingMapping = Assert.Single(viewModel.Merge.OutputLayout.Current.Rows);
        Assert.Equal("等待來源對應", pendingMapping.AfterSource);
        Assert.Contains("來源 BIN", pendingMapping.Detail, StringComparison.Ordinal);
        Assert.Equal("等待來源對應", Assert.Single(viewModel.Merge.OutputLayout.Current.CoverageSegments).SourceLabel);
        Assert.Equal("nt51950-customized-merge.bin", viewModel.Merge.MergeOutputFileName);
        _ = Assert.Single(viewModel.Merge.GeneralMergeMappings);

        viewModel.Merge.AddGeneralMergeMappingCommand.Execute(null);

        Assert.Equal(2, viewModel.Merge.GeneralMergeMappings.Count);
        viewModel.WorkflowSession.RemoveGeneralMappingRow(viewModel.Merge.GeneralMergeMappings[0]);
        GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
        Assert.Equal(1, mapping.Index);
        Assert.Equal("No source BIN selected", mapping.DisplayName);
        Assert.Contains("保留值", viewModel.Merge.OutputLayout.Current.Panel!.SummaryText, StringComparison.Ordinal);
        viewModel.SelectedLanguage = "English";
        Assert.Equal("Merge", viewModel.Merge.MergePreview.Title);
    }

    /// <summary>Verifies the Home Customized Merge shortcut opens Merge in General mode.</summary>
    [Fact]
    public void GeneralMergeShortcutOpensGeneralMergeMode()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.BeginGeneralMergeFromHomeCommand.Execute(null);
        viewModel.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);

        Assert.True(viewModel.IsMergeVisible);
        Assert.True(viewModel.Merge.IsGeneralMergeModeSelected);
        Assert.False(viewModel.Merge.IsNormalMergeModeSelected);
        Assert.Equal("Home > Merge", viewModel.Navigation.NavigationPath);
        Assert.False(viewModel.WorkflowSession.IsNumberSelectorVisible);
        Assert.True(viewModel.WorkflowSession.IsNumberSelectorPlaceholderVisible);
    }

    /// <summary>Verifies Standard Merge slots follow the selected profile instead of exposing LD globally.</summary>
    [Fact]
    public void MergeSlotsFollowSelectedProfileRequiredInputs()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.WorkflowSession.SelectedIc = "NT51926";

        Assert.Equal(["DP BIN", "TP BIN"], viewModel.Merge.MergeSlots.Select(slot => slot.Title));
        Assert.DoesNotContain(viewModel.Merge.MergeSlots, slot => slot.Title.Contains("LD", StringComparison.Ordinal));

        viewModel.WorkflowSession.SelectedIc = "NT51928";

        Assert.Equal(["DP BIN", "TP BIN", "LDC BIN"], viewModel.Merge.MergeSlots.Select(slot => slot.Title));
    }

    /// <summary>Verifies memory-map rows expose localized operation identity without raw compiler reason prose.</summary>
    [Fact]
    public void MergeMemoryRowsExposeReadableOperationDetails()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.WorkflowSession.SelectedIc = "NT51926";

        MemoryMapRowViewModel copyRow = Assert.Single(
            viewModel.Merge.OutputLayout.Current.Rows,
            row => row.RangeLabel == "0x00000-0x3BFFF (len 0x3C000)" && row.ActionLabel == "Copy");
        Assert.Equal("Initialization: 0xFF -> TP BIN", copyRow.FlowLabel);
        Assert.Contains("Sequence 100", copyRow.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("Reason:", copyRow.Detail, StringComparison.Ordinal);
    }

    /// <summary>Verifies representative Standard Merge workflow shapes through the Merge ViewModel command path.</summary>
    [Theory]
    [MemberData(nameof(StandardMergeUiGoldenCases))]
    public async Task BuildMergeFromViewModelMatchesRepresentativeGolden(string ic, string caseId)
    {
        ArgumentNullException.ThrowIfNull(ic);
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement goldenCase = golden.CaseByIc(ic, caseId);
        using var workspace = TempWorkspace.Create($"nvt-fw-combiner-ui-{ic}");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = $"NT{ic}";
        golden.CopyInputFilesToMergeSlots(viewModel, workspace, goldenCase);

        AssertStandardMergeInputsReady(viewModel, goldenCase, ic);
        Assert.True(viewModel.Merge.BuildMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.True(viewModel.Merge.BuildMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        string outputPath = workspace.PathFor("selected-output.bin");
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        await viewModel.ConfirmLooseBuildAsync(outputPath);

        string expectedPath = golden.ExpectedOutputPath(goldenCase);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal(outputPath, viewModel.RunSession.LastRunResult.Output);
        Assert.Contains("report ready", viewModel.RunSession.LastRunResult.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(
            viewModel.Reports.LoadedReport.OutputSha256[..Math.Min(12, viewModel.Reports.LoadedReport.OutputSha256.Length)],
            viewModel.RunSession.LastRunResult.Detail,
            StringComparison.Ordinal);
        Assert.True(File.Exists(outputPath), outputPath);
        GoldenAssert.AssertEqualsGolden(File.ReadAllBytes(expectedPath), File.ReadAllBytes(outputPath));
        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.True(viewModel.Reports.LoadedReport.HasOutputArtifactPath);
        Assert.Equal(outputPath, viewModel.Reports.LoadedReport.OutputArtifactPath);
        Assert.Equal(viewModel.Text.FormatInvariant("ReportOutputBytes", viewModel.Reports.LoadedReport.OutputSize), viewModel.Reports.LoadedReport.OutputSizeLabel);
        Assert.Equal("Committed output", viewModel.Reports.LoadedReport.OutputCommitmentLabel);
        Assert.True(viewModel.Reports.HasReportToast);
        Assert.Equal(1, viewModel.Reports.ReportToastOpacity);
        Assert.Equal(Path.GetFileName(outputPath), viewModel.Reports.ReportToastText);
    }

    /// <summary>Verifies Customized Merge UI runs explicit mapping rows through Preview and Build.</summary>
    [Fact]
    public async Task GeneralMergePreviewAndBuildUseExplicitMappingRows()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-customized-merge");
        // The view model applies a preparation on the thread that started it. Without a UI thread a
        // thread-pool continuation can swallow a concurrent mapping edit
        // (BUG-20261001-general-merge-stale-preparation-overwrites-session).
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13, 0x14]);
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            viewModel.ShowMergeCommand.Execute(null);
            viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            viewModel.Merge.GeneralMergeOutputLength = "0x10";
            GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
            mapping.SourceStartAddress = "0x1";
            mapping.TargetStartAddress = "0x4";
            mapping.Length = "0x3";
            List<string> propertyChanges = [];
            viewModel.Merge.PropertyChanged += (_, args) =>
            {
                if (!string.IsNullOrWhiteSpace(args.PropertyName))
                {
                    propertyChanges.Add(args.PropertyName);
                }
            };
            await viewModel.WorkflowSession.SetSlotFileAsync(
                mapping.MappingId,
                source,
                TestContext.Current.CancellationToken);
            FileStamp acceptedStamp = Assert.IsType<FileStamp>(mapping.AcceptedFileStamp);
            Assert.Contains(nameof(MergePresentationViewModel.MergeReadinessStatus), propertyChanges);
            Assert.Contains("maps 1 source BIN", viewModel.Merge.MergeReadinessStatus, StringComparison.Ordinal);
            viewModel.Merge.GeneralMergeOutputFillByte = "0x100";
            Assert.False(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
            Assert.False(viewModel.Merge.CanBuildMerge);
            viewModel.Merge.GeneralMergeOutputFillByte = "0xA5";
            await viewModel.Merge.Inspection.ActiveTask;
            Assert.Contains(
                viewModel.Merge.OutputLayout.Current.Rows,
                row => row.Detail.Contains("0xA5", StringComparison.Ordinal));
            Assert.Equal(acceptedStamp, mapping.AcceptedFileStamp);
            mapping.TargetStartAddress = "0x5";
            Assert.Equal(acceptedStamp, mapping.AcceptedFileStamp);
            mapping.TargetStartAddress = "0x4";
            await viewModel.Merge.Inspection.ActiveTask;
            Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
            Assert.True(viewModel.Merge.CanBuildMerge);
            Assert.True(viewModel.Merge.IsGeneralMergeModeSelected);
            Assert.False(viewModel.Merge.IsNormalMergeModeSelected);
            await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);
            Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
            Assert.True(viewModel.Merge.CanBuildMerge);
            Assert.True(viewModel.Merge.IsGeneralMergeModeSelected);
            string outputPath = workspace.PathFor("customized-merge.bin");
            await File.WriteAllBytesAsync(
                source,
                [0x10, 0x11, 0x99, 0x13, 0x14],
                TestContext.Current.CancellationToken);
            await viewModel.Merge.RequestBuildOutputDeliveryAsync();
            await viewModel.ConfirmLooseBuildAsync(outputPath);
            Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
            GoldenAssert.AssertEqualsGolden(
                (byte[])[0xA5, 0xA5, 0xA5, 0xA5, 0x11, 0x12, 0x13, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5],
                File.ReadAllBytes(outputPath));

            await viewModel.WorkflowSession.SetSlotFileAsync(
                mapping.MappingId,
                source,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                FileStamp.FromBytes([0x10, 0x11, 0x99, 0x13, 0x14]),
                mapping.AcceptedFileStamp);
            await viewModel.Merge.RequestBuildOutputDeliveryAsync();
            await viewModel.ConfirmLooseBuildAsync(outputPath);
            Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
            Assert.Equal(outputPath, viewModel.RunSession.LastRunResult.Output);
            GoldenAssert.AssertEqualsGolden(
                (byte[])[0xA5, 0xA5, 0xA5, 0xA5, 0x11, 0x99, 0x13, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5],
                File.ReadAllBytes(outputPath));
            using var document = JsonDocument.Parse(viewModel.Reports.LoadedReportJson);
            JsonElement root = document.RootElement;
            Assert.Equal("nt51950-customized-merge-logical-candidate", root.GetProperty("ProfileId").GetString());
            Assert.Equal("customized-merge", root.GetProperty("ExperienceId").GetString());
            JsonElement initialization = root.GetProperty("ImageInitialization");
            Assert.Equal(0x10, initialization.GetProperty("Capacity").GetInt64());
            Assert.Equal(0xA5, initialization.GetProperty("FillByte").GetInt32());
            JsonElement operation = Assert.Single(root.GetProperty("Operations").EnumerateArray());
            Assert.Equal("CopyRange", operation.GetProperty("Kind").GetString());
            Assert.Equal("Succeeded", operation.GetProperty("Status").GetString());
        });
    }

    /// <summary>Verifies Standard Merge Build validates the current context without a separate manual Preview.</summary>
    [Fact]
    public async Task BuildStandardMergeValidatesCurrentInputsWithoutManualPreview()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement goldenCase = golden.CaseByIc("51926", "nt51926-gen-flash");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-merge-gate");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        golden.CopyInputFilesToMergeSlots(viewModel, workspace, goldenCase);

        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        JsonProperty firstInput = goldenCase.GetProperty("inputs").EnumerateObject().First();
        string replacementCopyPath = workspace.PathFor($"{firstInput.Name}-copy.bin");
        File.Copy(golden.ManifestPath(firstInput.Value), replacementCopyPath);
        viewModel.SetSlotFile(StandardMergeGoldenManifest.SlotIdForAddressSpace(firstInput.Name), replacementCopyPath);

        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        viewModel.WorkflowSession.SelectedIc = "NT51927";
        await CurrentInspection(viewModel).ActiveTask;

        Assert.False(viewModel.Merge.CanBuildMerge);
        Assert.Equal(FirmwareSlotSemanticState.Error, viewModel.Merge.MergeTpSlot.SemanticState);

        JsonElement newIcCase = golden.CaseByIc("51927", "nt51927-gen-flash");
        foreach (JsonProperty input in newIcCase.GetProperty("inputs").EnumerateObject())
        {
            await viewModel.WorkflowSession.SetSlotFileAsync(
                StandardMergeGoldenManifest.SlotIdForAddressSpace(input.Name),
                golden.ManifestPath(input.Value),
                TestContext.Current.CancellationToken);
        }

        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        string oversizedTpPath = workspace.PathFor("tp-input-oversized.bin");
        byte[] tpBytes = File.ReadAllBytes(golden.ManifestPath(
            newIcCase.GetProperty("inputs").GetProperty("tp-input")));
        Assert.True(tpBytes.Length <= 0x40000);
        byte[] oversizedTp = new byte[0x40001];
        tpBytes.CopyTo(oversizedTp, 0);
        File.WriteAllBytes(oversizedTpPath, oversizedTp);
        viewModel.SetSlotFile(StandardMergeGoldenManifest.SlotIdForAddressSpace("tp-input"), oversizedTpPath);

        string outputPath = workspace.PathFor("source-view-standard-merge.bin");
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        await viewModel.ConfirmLooseBuildAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal("Build succeeded", viewModel.RunSession.LastRunResult.Title);
        Assert.True(File.Exists(outputPath), outputPath);
        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.False(viewModel.Reports.LoadedReport.HasPrimaryIssue);
    }

    /// <summary>Gets one normal DP/TP, LD-input, and DP Perspective Standard Merge golden case.</summary>
    public static TheoryData<string, string> StandardMergeUiGoldenCases()
    {
        TheoryData<string, string> cases = [];
        cases.Add("51926", "nt51926-gen-flash");
        cases.Add("51928", "nt51928-gen-flash");
        cases.Add("51950", "51950-dp-256k");
        return cases;
    }

}
