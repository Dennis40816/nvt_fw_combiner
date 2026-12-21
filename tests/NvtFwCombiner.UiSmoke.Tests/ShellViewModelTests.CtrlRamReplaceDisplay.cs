using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises CtrlRAM Replace input titles, guidance and typed mapping details.</summary>
public sealed partial class CtrlRamWorkflowTests
{
    /// <summary>Each selected CtrlRAM file has one visible node with its exact written range.</summary>
    [Fact]
    public async Task Nt51950GoldenCoverageDoesNotRepeatLogicalCtrlRamRegions()
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51950-fw200-single-auto-prj-676-20260717");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.WorkflowSession.SelectedNumber = "single";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("role").GetString() == "expected");
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-base",
            CanonicalGoldenTestData.ArtifactPath(baseArtifact),
            TestContext.Current.CancellationToken);
        Dictionary<string, string> slotsByFileName = new(StringComparer.Ordinal)
        {
            ["NF_Ctrlram.bin"] = "replace-ctrlram-nf",
            ["Normal_Ctrlram.bin"] = "replace-ctrlram-normal",
            ["VN_Ctrlram.bin"] = "replace-ctrlram-vn",
        };
        foreach (JsonElement artifact in fixtureCase.GetProperty("artifacts").EnumerateArray())
        {
            if (artifact.GetProperty("role").GetString() == "input" &&
                slotsByFileName.TryGetValue(
                    artifact.GetProperty("originalFileName").GetString()!,
                    out string? slotId))
            {
                await viewModel.WorkflowSession.SetSlotFileAsync(
                    slotId,
                    CanonicalGoldenTestData.ArtifactPath(artifact),
                    TestContext.Current.CancellationToken);
            }
        }
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel);
        Assert.Equal(3, panel.Nodes.Count);
        OutputLayoutNodeViewModel nf = Assert.Single(panel.Nodes,
            node => node.Node.SourceSlotId == "replace-ctrlram-nf");
        Assert.Equal("NF CtrlRAM", nf.DisplayName);
        Assert.Equal(["0x22C00–0x236FF"], nf.Ranges);
        Assert.Equal(0xB00, nf.Length);
        Assert.Equal("NfcMemoryCtrlRamNfFillBrush", nf.FillBrushKey);
        Assert.Contains(nf.Facts, fact => fact.Label == "Result" && fact.Value == "Replaced");
        Assert.Equal(["replace-ctrlram-nf", "replace-ctrlram-normal", "replace-ctrlram-vn"],
            panel.Nodes.Select(node => node.Node.SourceSlotId).Order(StringComparer.Ordinal));
        Assert.Equal(panel.Nodes.Count, panel.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>Partial NT51923 replacement keeps subtype hue and base-owned customer information.</summary>
    [Fact]
    public async Task Nt51923CtrlRamCustomerInformationUsesBaseFirmwarePresentation()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("nt51923-customer-info-memory");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51923";
        viewModel.WorkflowSession.SelectedNumber = "single";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-base",
            golden.ExpectedOutputPath(golden.CaseByIc("51923", "nt51923-gen-flash")),
            TestContext.Current.CancellationToken);
        FirmwareSlotViewModel normalSlot = Assert.Single(
            viewModel.Replace.ReplaceSlots,
            slot => slot.ReplaceInputRole == ReplaceInputRole.CtrlRam &&
                slot.CtrlRamDescriptionFacts?.TitleStem == "Normal CtrlRAM");
        long normalLength = Assert.Single(normalSlot.CtrlRamDescriptionFacts!.Sections).MaximumLength;
        await viewModel.WorkflowSession.SetSlotFileAsync(
            normalSlot.SlotId,
            workspace.Write($"{normalSlot.SlotId}.bin", new byte[checked((int)normalLength)]),
            TestContext.Current.CancellationToken);
        MemoryCoverageSegmentViewModel keptNf = Assert.Single(
            viewModel.Replace.ReplaceCoverageSegments,
            segment => segment.RegionId is { } regionId &&
                DynamicCtrlRamReplacementIds.GetRegionFamilyToken(regionId) == "NF");
        Assert.Equal(MemoryCoverageFillRole.CtrlRamNf, keptNf.FillRole);
        Assert.True(keptNf.UsesKeptPattern);
        Assert.False(keptNf.IsChanged);
        Assert.Equal("Kept", keptNf.ChangeLabel);
        Assert.Equal("Base flash", keptNf.SourceLabel);
        Assert.Equal("Source", keptNf.SourceFieldLabel);
        Assert.Equal("NF CtrlRAM", keptNf.DisplayTitle);
        Assert.Equal(
            "Output range keeps bytes from the base firmware.",
            keptNf.CompactDetail);
        Assert.Contains("NF CtrlRAM", keptNf.AccessibleDetail, StringComparison.Ordinal);
        Assert.NotEmpty(Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel).Nodes);
        Assert.Contains(viewModel.Replace.OutputLayout.Current.Panel!.Nodes,
            node => node.Node.Coverage.Any(segment => segment.IsPlannedWrite));
        (string SlotId, long MaximumLength)[] replacements =
        [
            .. viewModel.Replace.ReplaceSlots
                .Where(slot => slot.ReplaceInputRole == ReplaceInputRole.CtrlRam &&
                    slot.CtrlRamDescriptionFacts?.TitleStem is
                        "NF CtrlRAM" or "Normal CtrlRAM" or "MP CtrlRAM" or "VN CtrlRAM")
                .Select(slot => (
                    slot.SlotId,
                    Assert.Single(slot.CtrlRamDescriptionFacts!.Sections).MaximumLength)),
        ];
        Assert.Equal(4, replacements.Length);
        foreach ((string slotId, long maximumLength) in replacements)
        {
            await viewModel.WorkflowSession.SetSlotFileAsync(
                slotId,
                workspace.Write($"{slotId}.bin", new byte[checked((int)maximumLength)]),
                TestContext.Current.CancellationToken);
            FirmwareSlotViewModel inspectedSlot = Assert.Single(
                viewModel.Replace.ReplaceSlots,
                slot => slot.SlotId == slotId);
            Assert.Equal(
                FirmwareInputInspectionSeverity.Valid,
                inspectedSlot.InputInspectionSeverity);
            Assert.Equal(FirmwareSlotSemanticState.Verified, inspectedSlot.SemanticState);
        }

        MemoryCoverageSegmentViewModel customerInformation = Assert.Single(
            viewModel.Replace.ReplaceCoverageSegments,
            segment => segment.RegionId == "customer-info");
        Assert.Equal("0x3D000-0x3DFFF", customerInformation.AddressRangeLabel);
        Assert.Equal("Base flash", customerInformation.SourceLabel);
        Assert.Equal(MemoryCoverageFillRole.Kept, customerInformation.FillRole);
        Assert.True(customerInformation.UsesKeptPattern);
        Assert.Equal(
            "Output range keeps bytes from the base firmware.",
            customerInformation.CompactDetail);
        MemoryMapRowViewModel customerInformationRow = Assert.Single(
            viewModel.Replace.ReplaceMemoryRows,
            row => row.RangeLabel.StartsWith("0x3D000-0x3DFFF", StringComparison.Ordinal));
        Assert.Equal("Preserve", customerInformationRow.ActionLabel);
        Assert.Equal("Base flash", customerInformationRow.AfterSource);
        Assert.Contains(viewModel.Replace.ReplaceCoverageSegments, segment =>
            segment.FillRole == MemoryCoverageFillRole.CtrlRamNf);
        Assert.Contains(viewModel.Replace.ReplaceCoverageSegments, segment =>
            segment.FillRole == MemoryCoverageFillRole.CtrlRamNormal);
        Assert.Contains(viewModel.Replace.ReplaceCoverageSegments, segment =>
            segment.FillRole == MemoryCoverageFillRole.CtrlRamMp);
        Assert.Contains(viewModel.Replace.ReplaceCoverageSegments, segment =>
            segment.FillRole == MemoryCoverageFillRole.CtrlRamVn);
        MemoryCoverageSegmentViewModel plannedNf = Assert.Single(
            viewModel.Replace.ReplaceCoverageSegments,
            segment => segment.RegionId is { } regionId &&
                DynamicCtrlRamReplacementIds.GetRegionFamilyToken(regionId) == "NF");
        Assert.False(plannedNf.IsChanged);
        Assert.Equal("Will replace", plannedNf.ChangeLabel);
        Assert.Equal(
            "Output range will be written from NF CtrlRAM.",
            plannedNf.CompactDetail);
    }

    /// <summary>Verifies CtrlRAM slots refresh to the FWConfig-selected postbuild category after base load.</summary>
    [Fact]
    public async Task CtrlRamBaseFirmwareRefreshesVersionedNt51926Slots()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        viewModel.WorkflowSession.SelectedNumber = "cascade";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        using var golden = StandardMergeGoldenManifest.Load();
        string basePath = golden.ExpectedOutputPath(golden.CaseByIc("51926", "nt51926-gen-flash"));

        Assert.Contains(viewModel.Replace.ReplaceSlots, slot =>
            slot.SlotId == "replace-ctrlram-vn" &&
            slot.CtrlRamDescriptionFacts!.SourceFileName == "VN_Ctrlram.bin");

        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-base",
            basePath,
            TestContext.Current.CancellationToken);

        Assert.Null(viewModel.Replace.ReplaceBaseSlot.InputInspectionSeverity);
        Assert.Equal(
            FirmwareSlotSemanticState.Inspected,
            viewModel.Replace.ReplaceBaseSlot.SemanticState);
        Assert.Equal(
            WorkflowInspectionAttemptState.Succeeded,
            viewModel.Replace.Inspection.State);
        Assert.False(viewModel.Replace.CanBuildReplace);

        Assert.Contains(viewModel.Replace.CtrlRamRegions, region =>
            region.Name == "VN CtrlRAM" &&
            region.SizeHex == "len 0x1660");
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot =>
            slot.SlotId == "replace-ctrlram-vn" &&
            !slot.Description.Contains("VN_Ctrlram.bin", StringComparison.Ordinal) &&
            slot.Description.Contains("Max Size: 5,728\u00a0B", StringComparison.Ordinal));
        Assert.Equal("Waiting for CtrlRAM replacement", viewModel.Replace.ReplaceMemoryRangeLabel);
        MemoryCoverageSegmentViewModel pendingCoverage = Assert.Single(
            viewModel.Replace.ReplaceCoverageSegments);
        Assert.Equal("Waiting for CtrlRAM replacement", pendingCoverage.SourceLabel);
        Assert.Contains("at least one CtrlRAM region BIN", pendingCoverage.Detail, StringComparison.Ordinal);

        FirmwareSlotViewModel inputSlot = viewModel.Replace.ReplaceSlots.Single(slot =>
            slot.SlotId == "replace-ctrlram-vn");
        FirmwareInspectionSnapshot inspection = Assert.IsType<FirmwareInspectionSnapshot>(
            viewModel.Replace.ReplaceBaseSlot.CurrentInspectionProjection);
        inputSlot.FilePath = basePath;
        inputSlot.SetCurrentInspectionProjection(inspection);
        inputSlot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Verified");
        Assert.Contains(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Cascade");
        FirmwareSlotGroupViewModel cascadeGroup = viewModel.Replace.ReplaceSlotGroups.Single(
            group => group.Title == "Cascade");
        cascadeGroup.IsExpanded = false;

        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Same(inputSlot, viewModel.Replace.ReplaceSlots.Single(slot =>
            slot.SlotId == "replace-ctrlram-vn"));
        Assert.Same(inspection, inputSlot.CurrentInspectionProjection);
        Assert.Equal(FirmwareInputInspectionSeverity.Valid, inputSlot.InputInspectionSeverity);
        pendingCoverage = Assert.Single(viewModel.Replace.ReplaceCoverageSegments);
        Assert.Equal("等待 CtrlRAM 替換輸入", pendingCoverage.SourceLabel);
        Assert.Contains("至少一個 CtrlRAM 區域 BIN", pendingCoverage.Detail, StringComparison.Ordinal);
        Assert.Same(cascadeGroup, viewModel.Replace.ReplaceSlotGroups.Single(group => group.Title == "串接"));
        Assert.False(cascadeGroup.IsExpanded);
        Assert.Equal("1 個區域，尚未選擇。", cascadeGroup.SelectionSummary);
    }

    /// <summary>Verifies CtrlRAM guidance names accepted base forms once and retains source-size safety.</summary>
    [Fact]
    public void ReplaceBaseSlotNamesAcceptedFirmwareKindsWithoutBadges()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        var traditionalChinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);

        Assert.Equal("Base firmware", viewModel.Replace.ReplaceBaseSlot.Title);
        Assert.Equal("FlashCode / TP FW", viewModel.Replace.ReplaceBaseSlot.Subtitle);
        Assert.Equal(
            "基底韌體",
            traditionalChinese.GetReplaceBaseTitle(ExperienceIds.CtrlRamReplace));
        Assert.Equal("Use a complete base BIN; short files stop at their end and extra bytes are ignored.", viewModel.Text.CtrlRamInputFilesDetail);
        Assert.Equal("請使用完整的基底 BIN；較短的檔案讀到結尾為止，超出的 bytes 會忽略。", traditionalChinese.CtrlRamInputFilesDetail);
        Assert.Contains("Complete FlashCode or TP FW", viewModel.Replace.ReplaceBaseSlot.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("base flash", viewModel.Text.CtrlRamInputFilesDetail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("base flash", traditionalChinese.CtrlRamInputFilesDetail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("FlashCode", traditionalChinese.CtrlRamFirmwareVersionSourceDetail, StringComparison.Ordinal);
        Assert.Contains(viewModel.Replace.ReplaceSelectionMissingRows, row => row.Title == viewModel.Text.Get("ReplaceSelectionBaseMissing").Split('\n')[0] &&
            row.Meta == viewModel.Text.Get("ReplaceSelectionBaseMissing").Split('\n')[2]);

        viewModel.SelectedLanguage = "Traditional Chinese";
        Assert.Equal("基底韌體", viewModel.Replace.ReplaceBaseSlot.Title);
        Assert.Equal("FlashCode / TP FW", viewModel.Replace.ReplaceBaseSlot.Subtitle);
        viewModel.SelectedLanguage = "English";

        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        Assert.Equal(ExperienceIds.CtrlRamReplace, viewModel.Replace.SelectedReplaceMode);
        Assert.Equal("Base firmware", viewModel.Replace.ReplaceBaseSlot.Title);
        Assert.Equal("FlashCode / TP FW", viewModel.Replace.ReplaceBaseSlot.Subtitle);
    }

    /// <summary>CtrlRAM input titles consume typed group and DiffNF facts instead of English suffixes.</summary>
    [Fact]
    public void CtrlRamInputTitleUsesTypedGroupingFactsWithoutDeclaredSuffixes()
    {
        var facts = new CtrlRamInputDescriptionFacts(
            "NF_Ctrlram.bin",
            [new CtrlRamInputDescriptionSection(
                "NF CtrlRAM",
                ReplaceRegionGroup.Master,
                0x100,
                0x200,
                TitleStem: "NF CtrlRAM")],
            RequiresDiffNfMerge: true,
            TitleStem: "NF CtrlRAM",
            IsShared: false,
            TargetRegionCount: 1,
            InputGuidanceTargets: [new("nf-master", ReplaceRegionGroup.Master, 0x200, 0x100)]);

        (string englishTitle, _) = ShellTextResources.For(ShellLanguage.English).GetReplaceInputText(
            addressSpaceId: "replace-ctrlram-nf",
            ReplaceInputRole.CtrlRam,
            ReplaceRegionGroup.Master,
            declaredTitle: "NF CtrlRAM",
            declaredDescription: "Declared detail",
            facts);
        (string chineseTitle, _) = ShellTextResources.For(ShellLanguage.ChineseTraditional).GetReplaceInputText(
            addressSpaceId: "replace-ctrlram-nf",
            ReplaceInputRole.CtrlRam,
            ReplaceRegionGroup.Master,
            declaredTitle: "NF CtrlRAM",
            declaredDescription: "Declared detail",
            facts);

        Assert.Equal("NF CtrlRAM (Master) (DiffNFMerge output)", englishTitle);
        Assert.Equal("NF CtrlRAM（主控）（DiffNFMerge 輸出）", chineseTitle);
    }

    /// <summary>Verifies CtrlRAM plan rows promote readable region labels over raw postbuild filenames.</summary>
    [Fact]
    public void CtrlRamPlanRowsExposeReadablePrimaryLabels()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.WorkflowSession.SelectedIc = "NT51950";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.Equal("Waiting for Base BIN", viewModel.Replace.ReplaceMemoryRangeLabel);
        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceMemoryRows).AfterSource);
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title.StartsWith("NF CtrlRAM", StringComparison.Ordinal));
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title.StartsWith("Normal CtrlRAM", StringComparison.Ordinal));
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title.StartsWith("VN CtrlRAM", StringComparison.Ordinal));
        Assert.All(
            viewModel.Replace.ReplaceSlots.Where(slot => slot.SlotId.StartsWith("replace-ctrlram-", StringComparison.Ordinal)),
            slot =>
            {
                Assert.DoesNotContain(".bin", slot.Title, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("_", slot.Title, StringComparison.Ordinal);
            });
    }

    /// <summary>Verifies topology-neutral NT51950 inputs use Common while DiffDLM belongs to Cascade.</summary>
    [Fact]
    public void Nt51950DiffDlmUsesCommonOnlyForCascade()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.WorkflowSession.SelectedNumber = "cascade";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.Equal(["Cascade", "Common"], viewModel.Replace.ReplaceSlotGroups.Select(group => group.Title));
        FirmwareSlotGroupViewModel cascade = viewModel.Replace.ReplaceSlotGroups[0];
        FirmwareSlotGroupViewModel common = viewModel.Replace.ReplaceSlotGroups[1];
        Assert.Contains(cascade.Slots, slot => slot.Title == "DiffDLM");
        Assert.DoesNotContain(common.Slots, slot => slot.Title == "DiffDLM");
        Assert.Equal("Waiting for Base BIN", viewModel.Replace.ReplaceMemoryRangeLabel);
        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceCoverageSegments).SourceLabel);
        Assert.DoesNotContain(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Single IC");

        viewModel.WorkflowSession.SelectedNumber = "single";

        Assert.DoesNotContain(viewModel.Replace.ReplaceSlots, slot => slot.Title == "DiffDLM");
        Assert.Equal("Common", Assert.Single(viewModel.Replace.ReplaceSlotGroups).Title);
    }

    /// <summary>Verifies NT51927 three-chip CtrlRAM Replace exposes physical shared and per-chip inputs.</summary>
    [Fact]
    public void CtrlRamReplaceSlotsIncludeNt51927RightAndLeftSlaves()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51927";
        viewModel.WorkflowSession.SelectedNumber = "3";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "Normal CtrlRAM (Slave R)");
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "Normal CtrlRAM (Slave L)");
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "MP CtrlRAM (Slave R)");
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "MP CtrlRAM (Slave L)");
        Assert.Equal(8, viewModel.Replace.ReplaceSlots.Count(slot =>
            slot.SlotId.StartsWith("replace-ctrlram-", StringComparison.Ordinal)));
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "NF CtrlRAM (Shared)");
        Assert.Contains(viewModel.Replace.ReplaceSlots, slot => slot.Title == "VN CtrlRAM (Shared)");
        Assert.DoesNotContain(viewModel.Replace.ReplaceSlots, slot => slot.Title == "VN CtrlRAM (Slave L)");
        Assert.Contains(viewModel.Replace.CtrlRamRegions, region => region.Name == "Normal CtrlRAM (Slave R)");
        Assert.Contains(viewModel.Replace.CtrlRamRegions, region => region.Name == "Normal CtrlRAM (Slave L)");
        Assert.Contains(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Common" && group.IsExpanded);
        Assert.Contains(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Master" && group.IsExpanded);
        Assert.Contains(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Slave R" && !group.IsExpanded);
        Assert.Contains(viewModel.Replace.ReplaceSlotGroups, group => group.Title == "Slave L" && !group.IsExpanded);
        Assert.Equal(
            ["Common", "Master", "Slave R", "Slave L"],
            viewModel.Replace.ReplaceSlotGroups.Select(group => group.Title));
        Assert.NotEmpty(Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel).Segments);
        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceCoverageSegments).SourceLabel);
    }

    /// <summary>Verifies coverage summaries describe unchanged areas without presenting a Preserve region.</summary>
    [Fact]
    public void CtrlRamReplaceCoverageUsesBaseFirmwareAndChangedAreaWording()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51927";
        viewModel.WorkflowSession.SelectedNumber = "3";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.Equal("Waiting for Base BIN", viewModel.Replace.ReplaceMemoryRangeLabel);
        Assert.DoesNotContain(viewModel.Replace.ReplaceCoverageSegments, segment =>
            segment.SourceLabel.Contains("Base flash", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(viewModel.Replace.ReplaceMemoryRows, row =>
            row.BeforeSource.Contains("Base flash", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceCoverageSegments).SourceLabel);
    }

    /// <summary>Verifies the Replace selection overview keeps collapsed CtrlRAM choices discoverable.</summary>
    [Fact]
    public void ReplaceSelectionOverviewTracksSelectedCtrlRamTargets()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-ctrlram-selection");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51927";
        viewModel.WorkflowSession.SelectedNumber = "3";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.Equal("0 / 8 targets selected", viewModel.Replace.ReplaceSelectionCountLabel);
        Assert.DoesNotContain(viewModel.Replace.ReplaceCoverageSegments, static segment => segment.IsChanged);
        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceCoverageSegments).SourceLabel);
        Assert.Equal(viewModel.Text.Format("CtrlRamNotReady", "NT51927", "DP/CtrlRAM"),
            viewModel.Replace.ReplaceSelectionStatusLabel);
        Assert.Contains(viewModel.Replace.ReplaceSelectionMissingRows, row => row.Title == viewModel.Text.Get("ReplaceSelectionBaseMissing").Split('\n')[0]);
        Assert.Contains(viewModel.Replace.ReplaceSelectionMissingRows, row => row.Title == viewModel.Text.Get("ReplaceSelectionCtrlRamMissing").Split('\n')[0]);
        FirmwareSlotGroupViewModel slaveLGroup = viewModel.Replace.ReplaceSlotGroups.Single(group => group.Title == "Slave L");
        Assert.Equal("0/2", slaveLGroup.CountLabel);
        Assert.Equal("2 areas. None selected.", slaveLGroup.SelectionSummary);
        FirmwareSlotGroupViewModel sharedGroup = viewModel.Replace.ReplaceSlotGroups.Single(group => group.Title == "Common");
        Assert.Equal("0/2", sharedGroup.CountLabel);

        FirmwareSlotViewModel vn = viewModel.Replace.ReplaceSlots.Single(slot => slot.Title == "VN CtrlRAM (Shared)");
        Assert.Equal("Shared across 3 regions", vn.Description);
        Assert.Equal(3, vn.CtrlRamDescriptionFacts!.TargetRegionCount);
        viewModel.SetSlotFile(vn.SlotId, workspace.Write("vn.bin", [0x00]));

        Assert.Equal("Waiting for Base BIN", Assert.Single(viewModel.Replace.ReplaceCoverageSegments).SourceLabel);

        viewModel.SetSlotFile("replace-base", workspace.PathFor("base.bin"));

        sharedGroup = viewModel.Replace.ReplaceSlotGroups.Single(group => group.Title == "Common");
        Assert.Equal("1 / 8 targets selected", viewModel.Replace.ReplaceSelectionCountLabel);
        Assert.Equal("1/2", sharedGroup.CountLabel);
        Assert.Equal("1 selected / 2 areas.", sharedGroup.SelectionSummary);
        Assert.Equal(viewModel.Text.Format("CtrlRamNotReady", "NT51927", "DP/CtrlRAM"),
            viewModel.Replace.ReplaceSelectionStatusLabel);
        Assert.Empty(viewModel.Replace.ReplaceSelectionMissingRows);
        ReportLineViewModel selectedRow = Assert.Single(viewModel.Replace.ReplaceSelectionRows);
        Assert.Equal("VN CtrlRAM (Shared)", selectedRow.Title);
        Assert.Equal("vn.bin", selectedRow.Detail);
        Assert.Equal(
            "VN_Ctrlram.bin · VN CtrlRAM (Master): max 5728 B → 0x1CBD0; " +
            "VN CtrlRAM (Slave R): max 5728 B → 0x25BD0; " +
            "VN CtrlRAM (Slave L): max 5728 B → 0x2EBD0",
            selectedRow.Meta);

        viewModel.SelectedLanguage = "Traditional Chinese";
        ReportLineViewModel localizedRow = Assert.Single(viewModel.Replace.ReplaceSelectionRows);
        Assert.Equal(
            "VN_Ctrlram.bin · VN CtrlRAM（主控）：上限 5728 B → 0x1CBD0；" +
            "VN CtrlRAM（右側從屬）：上限 5728 B → 0x25BD0；" +
            "VN CtrlRAM（左側從屬）：上限 5728 B → 0x2EBD0",
            localizedRow.Meta);
        Assert.Equal(viewModel.Text.Get("ReplaceSelectionIncomplete"), viewModel.Replace.ReplaceSelectionRunHint);

        Assert.False(viewModel.Replace.IsReplaceSelectionModalOpen);
        viewModel.Replace.ShowReplaceSelectionCommand.Execute(null);
        Assert.True(viewModel.Replace.IsReplaceSelectionModalOpen);
        viewModel.Replace.CloseReplaceSelectionCommand.Execute(null);
        Assert.False(viewModel.Replace.IsReplaceSelectionModalOpen);
    }
}
