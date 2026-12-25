// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Panel geometry, coverage and details share one complete revision-bound publication.</summary>
public sealed class OutputLayoutPublicationTests
{
    /// <summary>Mutating caller lists cannot change any part of a published snapshot.</summary>
    [Fact]
    public void PublicationOwnsItsCoverageAndInputErrorCollections()
    {
        var segment = new MemoryCoverageSegmentViewModel("0x00000-0x00063", "input.bin", "Selected source",
            MemoryCoverageFillRole.Dp, rangeStart: 0, rangeEndExclusive: 100, addressSpaceId: "flash");
        List<MemoryCoverageSegmentViewModel> segments = [segment];
        List<string> errors = ["Original input error"];
        var model = new OutputLayoutPanelModel(segments, inputErrors: errors);
        segments.Clear(); errors.Clear();
        Assert.Equal([segment], model.Segments);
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
        PublishGeneral(child, services, first, ShellLanguage.English);
        OutputLayoutPublication previous = child.Current;
        ActiveSessionSnapshot second = await PrepareGeneralAsync(services, session, path, "0x40", "0x8");
        List<OutputLayoutPublication> observed = [];
        child.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            observed.Add(child.Current);
        };

        PublishGeneral(child, services, second, ShellLanguage.English);

        OutputLayoutPublication current = Assert.Single(observed);
        Assert.Same(current, child.Current);
        Assert.NotSame(previous, current);
        Assert.Equal(second.AuthoringRevision, current.Revision);
        Assert.NotEqual(previous.Revision, current.Revision);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(current.Panel);
        Assert.Equal("64 B", panel.CapacityLabel);
        Assert.Same(current.Layout!.InputAreas, panel.InputAreas);
        Assert.NotEmpty(panel.NodeRoots);
        Assert.Equal(current.CoverageSegments, panel.Segments);
        Assert.Equal(current.RangeLabel, panel.RangeLabel);
        MemoryCoverageSegmentViewModel coverage = Assert.Single(current.CoverageSegments,
            static segment => segment.RangeStart == 8 && segment.RangeEndExclusive == 12);
        Assert.Equal("source.bin", coverage.DisplayTitle);
        Assert.Contains(coverage, panel.Segments);
        Assert.NotEmpty(coverage.Detail);
        OutputLayoutNodeViewModel detail = Assert.Single(panel.Nodes,
            node => node.Node.SourceSlotId == coverage.SourceSlotId);
        Assert.Equal("0x00008–0x0000B", detail.AddressText);
        Assert.Equal("0x00004", detail.HexLength);
        Assert.Equal("map-1", detail.DisplayName);
        Assert.Contains(current.Rows, row => row.RangeLabel == coverage.RangeLabel && row.Detail == coverage.Detail);
        Assert.Equal("0x00000", current.StartAddress);
        Assert.Equal("0x0003F", current.EndAddress);
        Assert.Equal("0x0001F", previous.EndAddress);
        Assert.Equal("32 B", Assert.IsType<OutputLayoutPanelModel>(previous.Panel).CapacityLabel);
        Assert.Contains(previous.CoverageSegments, static segment => segment.RangeStart == 4 && segment.RangeEndExclusive == 8);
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
        PublishGeneral(child, services, accepted, ShellLanguage.English);
        OutputLayoutPanelModel acceptedPanel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);

        PublishGeneral(child, services, null, ShellLanguage.English);

        OutputLayoutPublication pending = child.Current;
        Assert.Null(pending.Revision);
        Assert.NotSame(acceptedPanel, pending.Panel);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, pending.Panel!.Notice!.Kind);
        Assert.Null(pending.Panel.InputAreas);
        Assert.Empty(pending.Panel.NodeRoots);
        Assert.All(pending.Panel.Segments, static segment =>
        {
            Assert.Null(segment.RangeStart);
            Assert.Null(segment.RangeEndExclusive);
        });
        Assert.Equal("Waiting for source mapping", pending.RangeLabel);
        MemoryCoverageSegmentViewModel coverage = Assert.Single(pending.CoverageSegments);
        Assert.Null(coverage.RangeStart);
        Assert.Equal(pending.RangeLabel, coverage.SourceLabel);
        Assert.Contains("source BIN", coverage.Detail, StringComparison.Ordinal);
        Assert.Equal(coverage.Detail, Assert.Single(pending.Rows).Detail);
    }

    /// <summary>Typed blocked status keeps its error, action and localized detail in the panel notice.</summary>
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

        child.Publish(PresentationTestHost.CreateServices("1.3.0").Composition, null, text,
            [slot], MemoryPendingPrerequisite.DpBin);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, panel.Notice!.Kind);
        MemoryCoverageSegmentViewModel coverage = Assert.Single(child.Current.CoverageSegments);
        Assert.Equal(MemoryDiagnosticSeverity.Error, coverage.DiagnosticSeverity);
        Assert.Equal(MemoryCoverageFillRole.Conflict, coverage.FillRole);
        Assert.Equal(text.GetDpInputSelectionReadinessDetail(status.SelectionReadiness), coverage.Detail);
        Assert.Equal(coverage.Detail, panel.Notice.Reason);
        Assert.Equal(child.Current.RangeLabel, panel.Notice.Title);
        Assert.Equal(child.Current.CoverageSegments, panel.Segments);
        Assert.Equal(MemoryPlanActionKind.Blocked, Assert.Single(child.Current.Rows).Action);
        Assert.Null(coverage.RangeStart);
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
        Assert.NotEqual(english.CoverageSegments[0].Detail, chinese.CoverageSegments[0].Detail);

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
        Assert.Equal(publication.CoverageSegments, publication.Panel.Segments);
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
        PresentationCompositionServices services = PresentationTestHost.CreateServices("1.3.0", host, static authoring => authoring).Composition;
        OutputLayoutPresentationViewModel child = new();
        var text = ShellTextResources.For(ShellLanguage.English);

        child.Publish(services, prepared.Snapshot, text, [], MemoryPendingPrerequisite.DpBin);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(child.Current.Panel);
        Assert.Null(panel.Notice);
        Assert.Equal(child.Current.CoverageSegments, panel.Segments);
        Assert.Equal(child.Current.StartAddress, panel.StartAddress);
        Assert.Equal("0x7FFFF", panel.EndAddress);
        Assert.Equal([CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpBInput],
            panel.NodeRoots.Where(static node => node.SourceSlotId is not null).Select(static node => node.SourceSlotId));
        Assert.Contains(panel.Segments, static segment => segment.SourceLabel == "TPA");
        Assert.Contains(panel.Segments, static segment => segment.SourceLabel == "TPB");
        Assert.Equal(prepared.Snapshot!.AuthoringRevision, child.Current.Revision);
        Assert.Contains(child.Current.Rows, static row => row.AfterSource == "TPA");
        Assert.Contains(child.Current.Rows, static row => row.AfterSource == "TPB");
        Assert.Contains(child.Current.CoverageSegments, segment => segment.SourceFieldLabel == text.MemoryInitializationLabel);
        Assert.All(child.Current.CoverageSegments, static segment => Assert.NotEmpty(segment.Detail));
        Assert.Equal("0x00000", child.Current.StartAddress);
        Assert.Equal(panel.EndAddress, child.Current.EndAddress);
    }

    /// <summary>Standard Merge retains every canonical target range and all three accepted source bindings.</summary>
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
        child.Publish(PresentationTestHost.CreateServices("1.3.0", host, static authoring => authoring).Composition,
            accepted, ShellTextResources.For(ShellLanguage.English), [], MemoryPendingPrerequisite.DpBin);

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
            panel.Segments.Select(static segment =>
                (segment.AddressSpaceId!, segment.RangeStart!.Value, segment.RangeEndExclusive!.Value, segment.SourceSlotId, segment.Disposition)));
        Assert.Equal(files.Keys.Order(StringComparer.Ordinal), panel.Segments.Where(static segment => segment.IsSelectedForWrite)
            .Select(static segment => segment.SourceSlotId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Dictionary<string, MemoryDisplaySource> sources = MemoryDisplaySourceProjection.SelectedSources(layout, accepted);
        Assert.Equal(files.Count, sources.Count);
        foreach (KeyValuePair<string, string> file in files)
        {
            Assert.Equal(new MemoryDisplaySource(Path.GetFileName(file.Value)), sources[file.Key]);
        }
        Assert.All(panel.Nodes, static node => Assert.NotEmpty(node.DisplayName));
    }

    /// <summary>Exact coverage preserves the shared-source hint and its absence in both languages.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaceSharedInputHintKeepsCrossGroupSources(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        MemoryCoverageSegmentViewModel[] segments =
        [
            Segment(0, 4, ReplaceRegionGroup.Common),
            Segment(4, 8, ReplaceRegionGroup.Common, kept: true),
            Segment(8, 12, ReplaceRegionGroup.Master),
        ];
        OutputLayoutPublication shared = Publish(segments);
        Assert.Equal(text.FormatMemorySharedInputHint("NF"), shared.Panel!.SharedInputHint);
        Assert.Null(Publish(segments[..2]).Panel!.SharedInputHint);

        OutputLayoutPublication Publish(MemoryCoverageSegmentViewModel[] ranges)
        {
            return ReplaceOutputLayoutProjection.Create(new(), text, "range", [], ranges,
                [], null, [], string.Empty);
        }

        MemoryCoverageSegmentViewModel Segment(long start, long end, ReplaceRegionGroup group, bool kept = false)
        {
            return new("range", "NF CtrlRAM", "detail", MemoryCoverageFillRole.CtrlRamNf,
                disposition: kept ? MemoryWorkflowDisposition.Kept : MemoryWorkflowDisposition.WillReplace,
                usesBaseFirmwarePattern: kept, sourceSlotId: kept ? "reference-base" : "ctrlram-nf",
                text: text, regionGroup: group, rangeStart: start, rangeEndExclusive: end,
                logicalCoverageGroupId: "slot:ctrlram-nf", contentRole: MemoryContentRole.CtrlRam,
                ctrlRamRegionRole: CtrlRamRegionRole.Nf, addressSpaceId: "flash");
        }
    }

    /// <summary>Retained prefixes keep source order, and technical traces still contribute to shared hints.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaceSharedInputHintKeepsSourceOrderAcrossPartialAndTraceSegments(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        MemoryCoverageSegmentViewModel[] segments =
        [
            Segment(0, ReplaceRegionGroup.Common, CtrlRamRegionRole.Nf, kept: true),
            Segment(4, ReplaceRegionGroup.Master, CtrlRamRegionRole.Vn),
            Segment(8, ReplaceRegionGroup.Common, CtrlRamRegionRole.Nf),
            Segment(12, ReplaceRegionGroup.SlaveRight, CtrlRamRegionRole.Vn),
            Segment(16, ReplaceRegionGroup.Master, CtrlRamRegionRole.Nf, primary: false),
        ];

        OutputLayoutPublication publication = ReplaceOutputLayoutProjection.Create(new(), text, "range", [],
            segments, [], null, [], string.Empty);

        Assert.Equal(text.FormatMemorySharedInputHint("NF / VN"), publication.Panel!.SharedInputHint);
        Assert.Equal(segments, publication.CoverageSegments);

        MemoryCoverageSegmentViewModel Segment(long start, ReplaceRegionGroup group, CtrlRamRegionRole role,
            bool kept = false, bool primary = true)
        {
            return new("range", "CtrlRAM", "detail", MemoryCoverageFillRole.CtrlRam,
                disposition: kept ? MemoryWorkflowDisposition.Kept : MemoryWorkflowDisposition.WillReplace,
                usesBaseFirmwarePattern: kept, sourceSlotId: kept ? "reference-base" : $"ctrlram-{role}",
                text: text, regionGroup: group, rangeStart: start, rangeEndExclusive: start + 4,
                logicalCoverageGroupId: $"slot:ctrlram-{role}", contentRole: MemoryContentRole.CtrlRam,
                ctrlRamRegionRole: role, addressSpaceId: "flash", isPrimaryContent: primary);
        }
    }

    private static void PublishGeneral(OutputLayoutPresentationViewModel child,
        PresentationCompositionServices services, ActiveSessionSnapshot? accepted, ShellLanguage language)
    {
        child.Publish(services, accepted, ShellTextResources.For(language), [],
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
