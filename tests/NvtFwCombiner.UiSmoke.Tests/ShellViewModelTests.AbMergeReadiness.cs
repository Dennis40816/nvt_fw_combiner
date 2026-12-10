using System.Text.Json;
using System.Reflection;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>Only AB compares peers; each TP count failure blocks the actual slots and recovers after correction.</summary>
    [Theory]
    [InlineData("NT51929", "different", "AB_TP_TOPOLOGY_MISMATCH")]
    [InlineData("NT51951", "different", "AB_TP_TOPOLOGY_MISMATCH")]
    [InlineData("NT51929", "zero", "firmware-config.chip-count-required")]
    [InlineData("NT51951", "zero", "firmware-config.chip-count-required")]
    [InlineData("NT51929", "unreadable", "firmware-config.chip-count-unreadable")]
    [InlineData("NT51951", "unreadable", "firmware-config.chip-count-unreadable")]
    public async Task AbTpCountErrorsBlockSlotsAndRecover(string ic, string defect, string issueCode)
    {
        using var workspace = TempWorkspace.Create("ab-count-ui");
        MainWindowViewModel model = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        model.ShowMergeCommand.Execute(null);
        model.WorkflowSession.SelectedIc = ic;
        model.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        byte[] good = ic == "NT51951" ? CreateUiAbFormatTpImage(0x84, 2) : CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102);
        // Both TP fixtures end their Backup at the NT51950/NT51951 layout-declared end flag (NVT-END-FLAG-1113-01).
        const int backup = UiTpBackupStart;
        good[backup + 0x17] = 2;
        byte[] bad = [.. good];
        if (defect == "unreadable") { bad[backup + 0xFFC] = 0xFF; }
        else { bad[backup + 0x17] = defect == "zero" ? (byte)0 : (byte)3; }
        await model.WorkflowSession.SetSlotFileAsync("dp-ab-input", workspace.Write("dp.bin", new byte[ic == "NT51951" ? 0x100000 : 0x80000]), TestContext.Current.CancellationToken);
        await model.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("a.bin", good), TestContext.Current.CancellationToken);
        await model.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("b.bin", good), TestContext.Current.CancellationToken);
        Assert.True(model.Merge.CanBuildMerge);
        if (ic == "NT51951")
        {
            FirmwareSlotViewModel ldc = Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "ldc-input");
            Assert.True(ldc.IsOptional);
            Assert.False(ldc.HasFile);
            Assert.False(ldc.BlocksBuild);
            Assert.Equal(FirmwareSlotKind.Dp, ldc.SlotKind);
        }
        await model.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("invalid-b.bin", bad), TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = model.Merge.MergeSlots.Single(static item => item.SlotId == "tp-b-input");
        Assert.True(slot.BlocksBuild);
        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, slot.InputInspectionSeverity);
        Assert.False(model.Merge.CanBuildMerge);
        Assert.DoesNotContain(issueCode, slot.InputInspectionStatus, StringComparison.Ordinal);
        Assert.Equal(AbMergeIssueText.Sentence(issueCode, ShellLanguage.English), slot.InputInspectionStatus);
        Assert.Contains(model.Merge.Issues.Projection.Model!.Issues, item => item.DetailLines[0] == issueCode);
        await model.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("fixed-b.bin", good), TestContext.Current.CancellationToken);
        Assert.False(slot.BlocksBuild);
        Assert.True(model.Merge.CanBuildMerge);
    }

    /// <summary>AB required inputs inspect independently in every order; only the final peer admits Build.</summary>
    [Theory]
    [InlineData("dp-ab-input,tp-a-input,tp-b-input")]
    [InlineData("dp-ab-input,tp-b-input,tp-a-input")]
    [InlineData("tp-a-input,dp-ab-input,tp-b-input")]
    [InlineData("tp-a-input,tp-b-input,dp-ab-input")]
    [InlineData("tp-b-input,dp-ab-input,tp-a-input")]
    [InlineData("tp-b-input,tp-a-input,dp-ab-input")]
    public async Task AbMergeAcceptsEveryRequiredInputOrder(string selectionOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selectionOrder);
        const int dpLength = 0x80000;
        const int tpLength = 0x40000;
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-selection-order");
        byte[] dp = new byte[dpLength];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, tpLength, major: 0x07, minor: 0x08, jira: 0x456);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("dp-ab.bin", dp),
            [CompositionAddressSpaceIds.TpAInput] = workspace.Write(
                "tp-a.bin",
                CreateUiAbTpImage(0x81, 0x00, 1, 4, 1, 0x5102)),
            [CompositionAddressSpaceIds.TpBInput] = workspace.Write(
                "tp-b.bin",
                CreateUiAbTpImage(0x82, 0x03, 2, 0, 0, 0x6A5C)),
        };
        string[] orderedSlotIds = selectionOrder.Split(',', StringSplitOptions.RemoveEmptyEntries);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        Assert.Equal(3, orderedSlotIds.Length);
        Assert.All(viewModel.Merge.MergeSlots, static slot => Assert.True(slot.CanSelectFile));
        for (int index = 0; index < orderedSlotIds.Length; index++)
        {
            string slotId = orderedSlotIds[index];
            await viewModel.WorkflowSession.SetSlotFileAsync(
                slotId,
                paths[slotId],
                TestContext.Current.CancellationToken);

            FirmwareSlotViewModel selected = viewModel.Merge.MergeSlots.Single(slot =>
                StringComparer.Ordinal.Equals(slot.SlotId, slotId));
            TestContext.Current.TestOutputHelper!.WriteLine($"{slotId}: {selected.InputInspectionStatus}");
            Assert.Contains(
                selected.SemanticState,
                new[] { FirmwareSlotSemanticState.Verified, FirmwareSlotSemanticState.Warning });
            Assert.False(selected.BlocksBuild);
            Assert.All(
                viewModel.Merge.MergeSlots.Where(slot => !slot.HasFile),
                static slot => Assert.True(slot.CanSelectFile));
            Assert.Equal(index == orderedSlotIds.Length - 1, viewModel.Merge.CanBuildMerge);
        }
    }

    /// <summary>Verifies NT51950 accepts a TP BIN within the 256 KiB limit even when it exceeds the declared overlay span.</summary>
    [Fact]
    public async Task PreviewNt51950AcceptsTpInputWithinMaximum()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-950-negative");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        byte[] dp = new byte[0x40000];
        dp.AsSpan(0xA000, 0x2D000).Fill(0xFF);
        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", dp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("tp.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)), TestContext.Current.CancellationToken);

        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null),
            string.Join(" | ", viewModel.Merge.MergeSlots.Select(static slot => slot.InputInspectionStatus)));
        Assert.True(viewModel.Merge.CanBuildMerge);

        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.True(viewModel.Merge.CanBuildMerge);
        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.True(viewModel.Reports.CanOpenReport);
        Assert.True(viewModel.Reports.HasReportToast);
        Assert.NotEmpty(viewModel.Reports.LoadedReport.Issues);
        Assert.All(viewModel.Reports.LoadedReport.Issues, static issue => Assert.Equal("warning", issue.Severity));
        Assert.False(viewModel.Reports.LoadedReport.HasPrimaryIssue);
        Assert.True(viewModel.Reports.LoadedReport.HasInputs);
        Assert.True(viewModel.Reports.LoadedReport.HasOperations);
    }

    /// <summary>NT51950 publishes processor readiness before the ordinary desktop Preview command executes.</summary>
    [Fact]
    public async Task Nt51950AbMergeRefreshesRuntimeReadinessForDesktopPreview()
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            "ab-merge",
            "nt51950-ab-boe-d82t80");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-runtime-readiness");
        GatedAbReadinessProxy? readinessGate = null;
        PresentationHostServices services = await PresentationTestHost.CreateConfiguredFormatServicesAsync(
            workspace, "0.10.5", inner =>
            {
                IAbMergeAuthoring proxy = DispatchProxy.Create<IAbMergeAuthoring, GatedAbReadinessProxy>();
                readinessGate = (GatedAbReadinessProxy)proxy;
                readinessGate.Inner = inner;
                return proxy;
            });
        MainWindowViewModel viewModel = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        foreach (JsonElement artifact in goldenCase.GetProperty("artifacts")
                     .EnumerateArray()
                     .Where(static candidate =>
                         candidate.GetProperty("role").GetString() == "input"))
        {
            string slotId = artifact.GetProperty("artifactId").GetString()!;
            string path = workspace.PathFor($"{slotId}.bin");
            File.Copy(CanonicalGoldenTestData.ArtifactPath(artifact), path);
            await viewModel.WorkflowSession.SetSlotFileAsync(
                slotId,
                path,
                TestContext.Current.CancellationToken);
        }

        Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.True(viewModel.Merge.CanBuildMerge);

        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);

        Assert.True(
            viewModel.RunSession.LastRunResult.Succeeded,
            viewModel.RunSession.LastRunResult.Detail);
        Assert.True(viewModel.Merge.CanBuildMerge);

        var finalLease = new WindowPublicationLease();
        viewModel.Merge.WindowPublication = finalLease;
        int postCloseReadinessNotifications = 0;
        viewModel.Merge.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MergePresentationViewModel.CanBuildMerge))
            {
                postCloseReadinessNotifications++;
            }
        };
        readinessGate!.Arm();
        Task refresh = viewModel.Merge.RefreshAbMergeActionReadinessAsync(TestContext.Current.CancellationToken);
        await readinessGate.Started.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        finalLease.Revoke();
        readinessGate.Release();
        await refresh;
        Assert.Equal(0, postCloseReadinessNotifications);
    }

    /// <summary>Informational AB facts cannot replace canonical session publication.</summary>
    [Fact]
    public async Task AbMergeFactsDoNotReplaceCanonicalStatus()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-canonical-gate");
        MainWindowViewModel viewModel = CreateBatchInspectionViewModel((_, inputs) =>
        [
            .. inputs.Select(input => new FirmwareInspectionSnapshotResult(
                input.InspectionId,
                new FirmwareInspectionSnapshot(null, null, null, null, null, null)
                {
                    AbMergeFacts = new AbMergeInputFacts(
                        input.AbMergeAddressSpaceId!,
                        []),
                })),
        ]);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        foreach (string slotId in new[]
                 {
                     CompositionAddressSpaceIds.DpAbInput,
                     CompositionAddressSpaceIds.TpAInput,
                     CompositionAddressSpaceIds.TpBInput,
                 })
        {
            await viewModel.WorkflowSession.SetSlotFileAsync(
                slotId,
                workspace.Write($"{slotId}.bin", [0xA5]),
                TestContext.Current.CancellationToken);
        }

        Assert.False(viewModel.Merge.CanBuildMerge);
    }

    /// <summary>A rejected AB input never publishes decoded facts, including after relocalization.</summary>
    [Fact]
    public async Task AbMergeExtensionErrorNeverPublishesFactsAcrossLanguageChange()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-extension-admission");
        byte[] tp = CreateUiAbTpImage(0x81, 0x00, 1, 4, 1, 0x5102);
        string acceptedPath = workspace.Write("tp-a.bin", tp);
        string rejectedPath = workspace.Write("tp-a.txt", tp);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            acceptedPath,
            TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = viewModel.Merge.MergeSlots.Single(static candidate =>
            candidate.SlotId == CompositionAddressSpaceIds.TpAInput);
        Assert.Contains(slot.FirmwareFacts, static fact => fact.Label == "TPA Version" && fact.Value == "T81-00");
        Assert.Contains(slot.FirmwareFacts, static fact => fact.Label == "Common FW Version");
        Assert.Contains(slot.FirmwareFacts, static fact => fact.Label == "PID" && fact.Value == "0x5102");

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            rejectedPath,
            TestContext.Current.CancellationToken);

        Assert.Equal(FirmwareSlotSemanticState.Error, slot.SemanticState);
        FirmwareInspectionSnapshot rejected = Assert.IsType<FirmwareInspectionSnapshot>(slot.CurrentInspectionProjection);
        Assert.True(Assert.IsType<AuthoringInputSlotStatus>(rejected.InputSlotStatus).BlocksBuild);
        Assert.Null(rejected.InputSlotStatus.FileStamp);
        Assert.False(viewModel.Merge.CanBuildMerge);
        Assert.Empty(slot.FirmwareFacts);

        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Empty(slot.FirmwareFacts);
        viewModel.SelectedLanguage = "English";
        Assert.Empty(slot.FirmwareFacts);
    }

    /// <summary>A topology transition rejects terminal health from the former exact compilation.</summary>
    [Fact]
    public async Task Nt51950TopologyChangeReinspectsSelectedAbInput()
    {
        const int singleCapacity = 0x80000;
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ab-topology-readiness");
        byte[] dp = new byte[singleCapacity];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, singleCapacity / 2, major: 0x07, minor: 0x08, jira: 0x456);
        string path = workspace.Write("single-dp-ab.bin", dp);
        MainWindowViewModel viewModel = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;

        byte[] tp = CreateUiAbFormatTpImage(0x84, 1);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-a-input", workspace.Write("a.bin", tp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync("tp-b-input", workspace.Write("b.bin", tp), TestContext.Current.CancellationToken);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            path,
            TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = viewModel.Merge.MergeSlots.Single(static candidate =>
            candidate.SlotId == CompositionAddressSpaceIds.DpAbInput);
        Assert.Equal(FirmwareInputInspectionSeverity.Valid, slot.InputInspectionSeverity);

        viewModel.WorkflowSession.SelectedNumber = "cascade";
        await CurrentInspection(viewModel).ActiveTask;

        Assert.Equal(path, slot.FilePath);
        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, slot.InputInspectionSeverity);
        Assert.True(slot.BlocksBuild);
        Assert.False(viewModel.Merge.CanBuildMerge);
    }

    /// <summary>Delays one action-readiness call until the test revokes publication.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852:Seal internal types",
        Justification = "DispatchProxy creates a runtime subclass.")]
    public class GatedAbReadinessProxy : DispatchProxy
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal IAbMergeAuthoring Inner { get; set; } = null!;
        internal Task Started => _started.Task;
        private bool _armed;

        internal void Arm()
        {
            _armed = true;
        }

        internal void Release()
        {
            _ = _release.TrySetResult();
        }

        /// <inheritdoc />
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2012:Use ValueTasks correctly",
            Justification = "DispatchProxy must forward the boxed ValueTask without consuming it.")]
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            ArgumentNullException.ThrowIfNull(args);
            return _armed && targetMethod.Name == nameof(IAbMergeAuthoring.GetActionReadinessAsync)
                ? ReadAfterGateAsync((ActiveSessionSnapshot)args[0]!, (CancellationToken)args[1]!)
                : targetMethod.Invoke(Inner, args);
        }

        private async ValueTask<CapabilityActionReadinessSnapshot?> ReadAfterGateAsync(
            ActiveSessionSnapshot session, CancellationToken cancellationToken)
        {
            _ = _started.TrySetResult();
            await _release.Task;
            return await Inner.GetActionReadinessAsync(session, cancellationToken);
        }
    }
}
