// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Panel geometry, coverage and details share one complete revision-bound publication.</summary>
public sealed class OutputLayoutPublicationTests
{
    /// <summary>Clearing the caller's input errors leaves the panel's copy intact.</summary>
    [Fact]
    public void PanelOwnsItsInputErrors()
    {
        List<string> errors = ["Original input error"];
        var model = new OutputLayoutPanelModel(new(), ShellTextResources.For(ShellLanguage.English), inputErrors: errors);
        errors.Clear();
        Assert.Equal(["Original input error"], model.InputErrors);
    }

    /// <summary>A new revision replaces panel, coverage, addresses and details in one observable change.</summary>
    [Fact]
    public async Task AcceptedRevisionReplacesTheCompleteDisplayOnce()
    {
        using var workspace = TempWorkspace.Create("output-layout-revision");
        string path = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        PresentationCompositionServices services = PresentationTestHost.CreateServices("1.3.0").Composition;
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        ActiveSessionSnapshot first = await PrepareGeneralAsync(services, session, path, "0x20", "0x4");
        OutputLayoutPresentationViewModel child = new();
        PublishGeneral(child, first, ShellLanguage.English);
        OutputLayoutPublication previous = child.Current;
        ActiveSessionSnapshot second = await PrepareGeneralAsync(services, session, path, "0x40", "0x8");
        List<OutputLayoutPublication> observed = [];
        child.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            observed.Add(child.Current);
        };

        PublishGeneral(child, second, ShellLanguage.English);

        OutputLayoutPublication current = Assert.Single(observed);
        Assert.Same(current, child.Current);
        Assert.NotSame(previous, current);
        Assert.Equal(second.AuthoringRevision, current.Revision);
        Assert.NotEqual(previous.Revision, current.Revision);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(current.Panel);
        Assert.Equal("64 B", panel.CapacityLabel);
        Assert.Same(current.Layout!.InputAreas, panel.InputAreas);
        Assert.Equal(["0x00000–0x00007", "0x00008–0x0000B", "0x0000C–0x0003F"],
            panel.Nodes.Select(node => node.AddressText));
        Assert.Same(current.Layout, panel.Layout);
        Assert.Equal(current.RangeLabel, panel.RangeLabel);
        OutputLayoutNodeViewModel detail = Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == "map-1");
        Assert.Equal("0x00004", detail.HexLength);
        Assert.Equal("map-1", detail.DisplayName);
        Assert.Equal("map-1, 0x00008–0x0000B, 4 B", detail.AccessibleName);
        Assert.Contains(new MemoryRegionFact("From", "map-1"), detail.Facts);
        Assert.Equal("0x00000", current.StartAddress);
        Assert.Equal("0x0003F", current.EndAddress);
        Assert.Equal("0x0001F", previous.EndAddress);
        Assert.Equal("32 B", Assert.IsType<OutputLayoutPanelModel>(previous.Panel).CapacityLabel);
        Assert.Equal("0x00004–0x00007", Assert.Single(previous.Panel!.Nodes, node => node.Node.SourceSlotId == "map-1").AddressText);
    }

    /// <summary>Pending input clears accepted geometry while keeping the original waiting text and details.</summary>
    [Fact]
    public async Task PendingPublicationReplacesAcceptedGeometryWithWaitingDetails()
    {
        using var workspace = TempWorkspace.Create("output-layout-pending");
        PresentationCompositionServices services = PresentationTestHost.CreateServices("1.3.0").Composition;
        ActiveSessionSnapshot accepted = await PrepareGeneralAsync(services,
            new AuthoringSessionState(ExperienceIds.GeneralMerge),
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), "0x20", "0x4");
        OutputLayoutPresentationViewModel child = new();
        PublishGeneral(child, accepted, ShellLanguage.English);
        OutputLayoutPanelModel acceptedPanel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);

        PublishGeneral(child, null, ShellLanguage.English);

        OutputLayoutPublication pending = child.Current;
        Assert.Null(pending.Revision);
        Assert.NotSame(acceptedPanel, pending.Panel);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, pending.Panel!.Notice!.Kind);
        Assert.Null(pending.Panel.InputAreas);
        Assert.Empty(pending.Panel.NodeRoots);
        Assert.Null(pending.Panel.Layout);
        Assert.Empty(pending.Panel.StartAddress);
        Assert.Empty(pending.Panel.EndAddress);
        Assert.Equal("Waiting for source mapping", pending.RangeLabel);
        Assert.Empty(pending.Panel.Nodes);
        Assert.Equal(0, pending.Panel.ErrorCount);
        Assert.Equal(pending.RangeLabel, pending.Panel.Notice.Title);
        Assert.Contains("source BIN", pending.Panel.Notice.Reason, StringComparison.Ordinal);
        Assert.Same(pending.Panel.Context.Notice, pending.Panel.Notice);
    }

    /// <summary>Blocked input publishes the error count and localized reason without a map.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockedPublicationRetainsTheLegacyError(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareSlotViewModel slot = new("dp", "DP BIN", "DP input", FirmwareSlotKind.Dp,
            addressSpaceId: "dp-input")
        {
            FilePath = "dp.bin",
        };
        AuthoringInputSlotStatus status = new(
            new CapabilityRouteIdentity("NT-SYNTHETIC", ExperienceIds.StandardMerge, "none", "default"),
            new ResolutionToken("layout-blocked"), new AuthoringRevision(1), new string('a', 64), null,
            new InputSelectionMemberReadiness("dp-input", true, ResolvedChildReadiness.Blocked, false,
                "Unresolved prerequisite", null), "dp-input", null, null, null, "dp.bin");
        slot.ApplyExperienceText(text);
        FirmwareInspectionProjection.ApplyInputSlotInspection(slot, status, text);
        OutputLayoutPresentationViewModel child = new();

        child.Publish(null, text, [slot], MemoryPendingPrerequisite.DpBin);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, panel.Notice!.Kind);
        Assert.False(panel.CanShowMap);
        Assert.Equal(1, panel.ErrorCount);
        Assert.Equal(text.GetDpInputSelectionReadinessDetail(status.SelectionReadiness), panel.Notice.Reason);
        Assert.Same(panel.Context.Notice, panel.Notice);
        Assert.Equal(child.Current.RangeLabel, panel.Notice.Title);
        Assert.Null(panel.Layout);
        Assert.Empty(panel.Nodes);
    }

    /// <summary>Language and mode switches publish fresh text and cannot retain another mode's panel.</summary>
    [AvaloniaFact]
    public async Task LanguageAndModeSwitchesKeepOneDisplayOwner()
    {
        using var workspace = TempWorkspace.Create("output-layout-language-mode");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowMergeCommand.Execute(null);
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x20";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.Length = "0x4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        OutputLayoutPresentationViewModel child = shell.Merge.OutputLayout;
        OutputLayoutPublication english = child.Current;
        OutputLayoutPanelModel englishPanel = Assert.IsType<OutputLayoutPanelModel>(english.Panel);

        shell.SelectedLanguage = "Traditional Chinese";

        OutputLayoutPublication chinese = child.Current;
        Assert.NotSame(english, chinese);
        Assert.Equal(english.Revision, chinese.Revision);
        OutputLayoutPanelModel chinesePanel = Assert.IsType<OutputLayoutPanelModel>(chinese.Panel);
        Assert.NotSame(englishPanel, chinesePanel);
        Assert.Equal(englishPanel.CapacityLabel, chinesePanel.CapacityLabel);
        Assert.Equal(englishPanel.StartAddress, chinesePanel.StartAddress);
        Assert.Equal(englishPanel.EndAddress, chinesePanel.EndAddress);
        Assert.Contains("保留值", shell.Merge.OutputLayout.Current.Panel!.SummaryText, StringComparison.Ordinal);
        OutputLayoutNodeViewModel source = Assert.Single(englishPanel.Nodes, node => node.Node.SourceSlotId == mapping.MappingId);
        OutputLayoutNodeViewModel localized = Assert.Single(chinesePanel.Nodes, node => node.Node.SourceSlotId == mapping.MappingId);
        Assert.Equal("Source 1 · source.bin", source.DisplayName);
        Assert.Equal("來源 1 · source.bin", localized.DisplayName);
        Assert.Contains(new MemoryRegionFact("From", "Source 1 · source.bin"), source.Facts);
        Assert.Contains(new MemoryRegionFact("來源", "來源 1 · source.bin"), localized.Facts);

        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;

        Assert.Same(child, shell.Merge.OutputLayout);
        Assert.NotSame(chinesePanel, child.Current.Panel);
        // Standard Merge has no inputs yet: it waits and carries nothing from the General layout.
        Assert.Equal(OutputLayoutNoticeKind.Waiting, child.Current.Panel!.Notice!.Kind);
        Assert.Empty(child.Current.Panel.CapacityLabel);
        Assert.NotSame(chinese, child.Current);

        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(englishPanel.CapacityLabel, child.Current.Panel!.CapacityLabel);
        Assert.Equal("0x0001F", child.Current.EndAddress);
        _ = Assert.Single(shell.Merge.GeneralMergeMappings);
        Assert.Same(mapping, shell.Merge.GeneralMergeMappings[0]);
    }

    /// <summary>Unchanged context notification does not create or replace a panel publication.</summary>
    [AvaloniaFact]
    public void ContextNotificationKeepsTheCurrentPanelPublication()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowMergeCommand.Execute(null);
        OutputLayoutPublication current = shell.Merge.OutputLayout.Current;
        shell.Merge.PublishAcceptedModeContext();
        Assert.Same(current, shell.Merge.OutputLayout.Current);
        Assert.Same(current.Panel, shell.Merge.OutputLayout.Current.Panel);
    }

    /// <summary>A memory display refresh replaces the complete panel input exactly once.</summary>
    [AvaloniaFact]
    public void MemoryDisplayRefreshPublishesOnePanelModel()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowMergeCommand.Execute(null);
        List<OutputLayoutPublication> observed = [];
        shell.Merge.OutputLayout.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            observed.Add(shell.Merge.OutputLayout.Current);
        };
        shell.Merge.RefreshMergeMemoryMapState();
        OutputLayoutPublication publication = Assert.Single(observed);
        Assert.Same(publication, shell.Merge.OutputLayout.Current);
        Assert.NotNull(publication.Panel);
        Assert.Same(publication.Layout, publication.Panel.Layout);
        Assert.Equal(publication.RangeLabel, publication.Panel.RangeLabel);
    }

    /// <summary>An accepted scratch-space layout retains both TP sources, initialization and complete panel ranges.</summary>
    [Fact]
    public void ScratchSpaceCompositionPublishesTheCompletePanel()
    {
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        byte[] tp = new byte[0x40000];
        tp[0x36001] = 0xFF;
        tp[0x36017] = 1;
        byte[] signature = [0, 0x4E, 0x56, 0x54];
        signature.CopyTo(tp, 0x36FFC);
        CompiledAuthoringSessionPreparation prepared = host.AbMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51932", null,
            [new(CompositionAddressSpaceIds.TpAInput, "a.bin", tp), new(CompositionAddressSpaceIds.TpBInput, "b.bin", tp)],
            AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        OutputLayoutPresentationViewModel child = new();
        var text = ShellTextResources.For(ShellLanguage.English);

        child.Publish(prepared.Snapshot, text, [], MemoryPendingPrerequisite.DpBin);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);
        Assert.Null(panel.Notice);
        Assert.Same(child.Current.Layout, panel.Layout);
        Assert.Equal(child.Current.StartAddress, panel.StartAddress);
        Assert.Equal("0x7FFFF", panel.EndAddress);
        Assert.Equal([(CompositionAddressSpaceIds.TpAInput, "TPA"), (CompositionAddressSpaceIds.TpBInput, "TPB")],
            panel.Nodes.Where(node => node.Node.SourceSlotId is not null).Select(node => (node.Node.SourceSlotId!, node.DisplayName)));
        Assert.Contains(panel.Layout!.AfterSegments, segment => text.GetMemorySourceLabel(segment) == "TPA");
        Assert.Contains(panel.Layout.AfterSegments, segment => text.GetMemorySourceLabel(segment) == "TPB");
        Assert.Contains(panel.Nodes, node => node.Facts.Any(fact => fact.Label == text.MemoryInitializationLabel));
        Assert.Equal("0x00000", child.Current.StartAddress);
        Assert.Equal(panel.EndAddress, child.Current.EndAddress);
    }

    /// <summary>Standard Merge retains the target ranges and labels each input by its slot.</summary>
    [Fact]
    public void AcceptedStandardMergePublishesItsWritesAndFiles()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51928", "nt51928-gen-flash").GetProperty("inputs");
        Dictionary<string, string> files = new[]
        {
            CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput, CompositionAddressSpaceIds.LdcInput,
        }.ToDictionary(static id => id, id => golden.ManifestPath(inputs.GetProperty(id)), StringComparer.Ordinal);
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51928",
            [.. files.Select(static file => new CompiledAuthoringSelectedInput(file.Key, file.Value, File.ReadAllBytes(file.Value)))]);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        ResolvedCapability capability = accepted.ExactCapability!;
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, accepted, capability.CompiledComposition);
        OutputLayoutPresentationViewModel child = new();
        child.Publish(accepted, ShellTextResources.For(ShellLanguage.English), [], MemoryPendingPrerequisite.DpBin);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);
        Assert.Null(panel.Notice);
        Assert.Equal(accepted.AuthoringRevision, child.Current.Revision);
        Assert.Same(child.Current.Layout!.InputAreas, panel.InputAreas);
        Assert.Equal(panel.InputAreas!.Values.Select(static input => input.SourceSlotId), panel.NodeRoots.Where(static node => node.SourceSlotId is not null).Select(static node => node.SourceSlotId));
        Assert.NotEmpty(panel.Nodes);
        Assert.Equal("0x00000", panel.StartAddress);
        Assert.Equal(FormattableString.Invariant($"0x{layout.Capacity - 1:X5}"), panel.EndAddress);
        Assert.Equal(layout.AfterSegments.Select(static segment =>
            (segment.AddressSpaceId, segment.Range.Start, segment.Range.EndExclusive, segment.SourceSlotId, segment.Disposition)),
            panel.Layout!.AfterSegments.Select(static segment =>
                (segment.AddressSpaceId, segment.Range.Start, segment.Range.EndExclusive, segment.SourceSlotId, segment.Disposition)));
        Assert.Equal(files.Keys.Order(StringComparer.Ordinal), panel.Layout.AfterSegments.Where(static segment => segment.IsPlannedWrite)
            .Select(static segment => segment.SourceSlotId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Equal(files.Count, panel.Nodes.Count(static node => node.Node.SourceSlotId is not null));
        Assert.Equal("DP BIN", Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == CompositionAddressSpaceIds.DpInput).DisplayName);
        Assert.Equal("TP BIN", Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == CompositionAddressSpaceIds.TpInput).DisplayName);
        Assert.Equal("LDC BIN", Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == CompositionAddressSpaceIds.LdcInput).DisplayName);
        Assert.All(panel.Nodes, static node => Assert.NotEmpty(node.DisplayName));
    }

    /// <summary>Only inputs written to several groups appear in the hint, in layout order.</summary>
    [Fact]
    public async Task ReplaceSharedInputHintKeepsCrossGroupSources()
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectEvidenceCase(
            "ctrlram-replace", "nt51927-3chip-self-20260705");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.WorkflowSession.SelectedIc = "NT51927";
        shell.WorkflowSession.SelectedNumber = "3";
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        CanonicalCtrlRamTestData.SetBaseSlot(shell, fixture);
        shell.WorkflowSession.SelectedNumber = "3";
        await shell.Replace.Inspection.ActiveTask;

        FirmwareSlotViewModel normal = Assert.Single(shell.Replace.ReplaceSlots, slot => slot.Title == "Normal CtrlRAM (Slave R)");
        shell.SetSlotFile(normal.SlotId, CanonicalCtrlRamTestData.ReplacementPathFor(fixture, normal.SlotId));
        OutputLayoutPanelModel single = Assert.IsType<OutputLayoutPanelModel>(shell.Replace.OutputLayout.Current.Panel);
        Assert.Equal("Normal CtrlRAM (Slave R)", Assert.Single(single.Nodes).DisplayName);
        Assert.Null(single.SharedInputHint);

        shell.SetSlotFile("replace-ctrlram-vn", CanonicalCtrlRamTestData.ReplacementPathFor(fixture, "replace-ctrlram-vn"));
        Assert.Equal("VN: shared inputs, separate target ranges.", shell.Replace.OutputLayout.Current.Panel.SharedInputHint);
        shell.SetSlotFile("replace-ctrlram-nf", CanonicalCtrlRamTestData.ReplacementPathFor(fixture, "replace-ctrlram-nf"));
        Assert.Equal("NF / VN: shared inputs, separate target ranges.", shell.Replace.OutputLayout.Current.Panel.SharedInputHint);

        shell.SelectedLanguage = "Traditional Chinese";
        Assert.Equal("NF / VN：共用輸入，各自保留獨立目標範圍。", shell.Replace.OutputLayout.Current.Panel.SharedInputHint);
    }

    /// <summary>Retained prefixes keep source order, and header or checksum traces still count for the shared hint.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaceSharedInputHintKeepsSourceOrderAcrossPartialAndTraceSegments(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        MemoryLayoutSegment[] segments =
        [
            Segment(0, ReplaceRegionGroup.Common, CtrlRamRegionRole.Nf, kept: true),
            Segment(4, ReplaceRegionGroup.Master, CtrlRamRegionRole.Vn),
            Segment(8, ReplaceRegionGroup.Common, CtrlRamRegionRole.Nf),
            Segment(12, ReplaceRegionGroup.SlaveRight, CtrlRamRegionRole.Vn),
            Segment(16, ReplaceRegionGroup.Master, CtrlRamRegionRole.Nf, trace: true),
        ];

        Assert.Equal(text.FormatMemorySharedInputHint("NF / VN"),
            OutputLayoutPanelModel.FormatSharedInputHint(segments, text));

        static MemoryLayoutSegment Segment(long start, ReplaceRegionGroup group, CtrlRamRegionRole role,
            bool kept = false, bool trace = false)
        {
            string id = FormattableString.Invariant($"range-{start}");
            var range = new ByteRange(start, 4);
            FirmwareRegion? region = trace ? new(id, null, FirmwareRegionOwner.System, FirmwareRegionKind.Checksum,
                range, FirmwareWriteConstraint.WholeRegion) : null;
            string source = kept ? "reference-base" : $"ctrlram-{role}";
            return new(id, "flash", range, id, region, MemoryContentRole.CtrlRam,
                kept ? MemoryWorkflowDisposition.Kept : MemoryWorkflowDisposition.WillReplace,
                MemoryEndpointIdentity.NotApplicable, MemoryBankIdentity.NotApplicable, MemoryProcessorEffect.None,
                MemoryDiagnosticSeverity.None, MemoryObservedChange.NotObserved, MemorySelectionState.NotSelected,
                MemoryFocusState.NotFocused, source, source, [], [], $"slot:ctrlram-{role}", group, role);
        }
    }

    private static void PublishGeneral(OutputLayoutPresentationViewModel child,
        ActiveSessionSnapshot? accepted, ShellLanguage language)
    {
        child.Publish(accepted, ShellTextResources.For(language), [],
            MemoryPendingPrerequisite.GeneralMergeSourceMapping);
    }

    private static async Task<ActiveSessionSnapshot> PrepareGeneralAsync(PresentationCompositionServices services,
        AuthoringSessionState session, string path, string outputLength, string targetStart)
    {
        AuthoringMappingState mapping = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "map-1", path, "0x0", targetStart, "0x4");
        Assert.True(GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft([mapping],
            out GeneralMappingDraftState? mappings, out _));
        Assert.True(new GeneralMergeInitializerInput(outputLength).TryResolve(
            out GeneralMergeOutputInitializer? initializer, out _));
        Assert.NotNull(initializer);
        GeneralAuthoringSessionPreparation prepared = await services.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51926", new GeneralMergeDraftState(initializer, mappings),
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
    }
}
