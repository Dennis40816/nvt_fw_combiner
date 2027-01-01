using System.Text;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    private const string RuleJson = """
        {
          "schemaVersion":"3.0", "name":"Two copies", "ic":"NT51926", "mode":"customized-merge",
          "output":{"size":"0x10","fill":"0xA5"},
          "copies":[
            {"from":"left","at":"0x1","to":"0x2","length":"0x2"},
            {"from":"right","at":"0x0","to":"0xA","length":"0x3"}
          ],
          "scripts":[]
        }
        """;

    /// <summary>Creates a Merge page with the requested IC and merge mode.</summary>
    internal static MainWindowViewModel CreateRulePage(
        string ic = "NT51926", string mergeMode = ExperienceIds.GeneralMerge)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = ic;
        shell.Merge.SelectedMergeMode = mergeMode;
        return shell;
    }

    private static async Task BindRuleRowAsync(MainWindowViewModel shell, int index, string path)
    {
        await shell.WorkflowSession.SetSlotFileAsync(shell.Merge.GeneralMergeMappings[index].MappingId,
            path, TestContext.Current.CancellationToken);
    }

    private static async Task<byte[]> BuildRulePageAsync(MainWindowViewModel shell, string path)
    {
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        await shell.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(path);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        return await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
    }

    /// <summary>A report keeps its own inputs and output protected after a different rule opens.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ReportSavePreservesTheFilesOfTheOriginalBuild(bool reopenHistory, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        byte[] original = Encoding.UTF8.GetBytes(RuleJson);
        string rule = workspace.Write("layout.json", original);
        string input = workspace.Write("left.bin", [1, 2, 3]);
        string output = workspace.PathFor("output.bin");
        Assert.True(await shell.Merge.OpenRuleAsync(rule));
        await BindRuleRowAsync(shell, 0, input);
        await BindRuleRowAsync(shell, 1, workspace.Write("right.bin", [4, 5, 6]));
        byte[] built = await BuildRulePageAsync(shell, output);
        ReportPresentationViewModel reports = shell.Reports;
        string json = reports.LoadedReportJson;
        ReportHistoryEntryViewModel entry = reports.ReportHistoryEntries[0];
        Assert.True(await shell.Merge.OpenRuleAsync(workspace.Write("another.json", original)));
        if (reopenHistory)
        {
            reports.LoadReportJson(ReportJsonSamples.Succeeded(), "other.json");
            await reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(entry);
        }

        Assert.Equal(json, reports.LoadedReportJson);
        foreach (string path in new[] { rule, input, output })
        {
            await RunReportsListTests.SaveLocalReportAsync(reports, path);
            string name = Path.GetFileName(path);
            string message = chinese
                ? $"無法儲存報告。\n「{name}」是這次執行的檔案，無法覆寫。\n請選擇其他檔案。"
                : $"The report could not be saved.\n{name} belongs to this run and cannot be overwritten.\nChoose another file.";
            Assert.Equal(message, reports.ReportToastText);
            Assert.Contains(message, reports.ReportToast.AccessibleName, StringComparison.Ordinal);
        }
        Assert.Equal(original, await File.ReadAllBytesAsync(rule, TestContext.Current.CancellationToken));
        byte[] inputBytes = await File.ReadAllBytesAsync(input, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 2, 3], inputBytes);
        Assert.Equal(built, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        string report = workspace.PathFor("report.json");
        await RunReportsListTests.SaveLocalReportAsync(reports, report);
        Assert.Equal(json, await File.ReadAllTextAsync(report, TestContext.Current.CancellationToken));
    }

    /// <summary>Incomplete rules cannot run. Complete rules use the manual execution path.</summary>
    [AvaloniaFact]
    public async Task SavedRuleRequiresEverySlotAndBuildsTheSameImageAsManualRows()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string first = workspace.Write("left.bin", [1, 2, 3]);
        string second = workspace.Write("right.bin", [4, 5, 6]);
        MainWindowViewModel opened = CreateRulePage();
        MergePresentationViewModel merge = opened.Merge;
        Assert.False(merge.WouldDiscardRuleRows);
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        Assert.True(merge.WouldDiscardRuleRows);
        Assert.Equal("Two copies", merge.CurrentRuleName);
        Assert.All(merge.GeneralMergeMappings, row => Assert.False(row.HasFile));
        await BindRuleRowAsync(opened, 0, first);
        Assert.False(merge.PreviewMergeCommand.CanExecute(null));
        Assert.False(merge.BuildMergeCommand.CanExecute(null));
        Assert.False(merge.CanBuildMerge);
        GeneralMergeMappingViewModel missing = merge.GeneralMergeMappings[1];
        Assert.Equal("right", missing.DisplayName);
        Assert.True(missing.HasAuthoringIssue);
        Assert.Equal(merge.Text.Format("RuleMissingBin", "right"), missing.IssueMessage);
        opened.SelectedLanguage = "Traditional Chinese";
        Assert.Equal(merge.Text.Format("RuleMissingBin", "right"), missing.IssueMessage);
        await BindRuleRowAsync(opened, 1, second);
        Assert.False(missing.HasAuthoringIssue);
        byte[] actual = await BuildRulePageAsync(opened, workspace.PathFor("opened.bin"));

        MainWindowViewModel manual = CreateRulePage();
        manual.Merge.GeneralMergeOutputLength = "0x10";
        manual.Merge.GeneralMergeOutputFillByte = "0xA5";
        manual.Merge.AddGeneralMergeMapping();
        GeneralMergeMappingViewModel left = manual.Merge.GeneralMergeMappings[0];
        left.SourceStartAddress = "1";
        left.TargetStartAddress = "2";
        left.Length = "2";
        GeneralMergeMappingViewModel right = manual.Merge.GeneralMergeMappings[1];
        right.TargetStartAddress = "0xA";
        right.Length = "3";
        await BindRuleRowAsync(manual, 0, first);
        await BindRuleRowAsync(manual, 1, second);
        Assert.Equal(await BuildRulePageAsync(manual, workspace.PathFor("manual.bin")), actual);
        Assert.Equal(0xA5, actual[0]);
    }

    /// <summary>All copies of a slot follow selection, recapture and clearing together.</summary>
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task RepeatedSlotSharesFileAndClearButRemovalOnlyDropsOneCopy(int index)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        string json = RuleJson.Replace("right", "left", StringComparison.Ordinal);
        Assert.True(await merge.OpenRuleAsync(workspace.Write("shared.json", Encoding.UTF8.GetBytes(json))));
        string path = workspace.Write("input.bin", [1, 2, 3]);
        await BindRuleRowAsync(shell, index, path);
        Assert.All(merge.GeneralMergeMappings, row => Assert.Equal(path, row.FilePath));
        Assert.True(merge.CanBuildMerge, merge.MergeReadinessStatus);
        byte[] changed = [4, 5, 6];
        await File.WriteAllBytesAsync(path, changed, TestContext.Current.CancellationToken);
        await BindRuleRowAsync(shell, index, path);
        Assert.All(merge.GeneralMergeMappings, row => Assert.Equal(FileStamp.FromBytes(changed), row.AcceptedFileStamp));
        await shell.WorkflowSession.ClearSlotFileAsync(merge.GeneralMergeMappings[1 - index].MappingId,
            TestContext.Current.CancellationToken);
        Assert.All(merge.GeneralMergeMappings, row => Assert.False(row.HasFile));
        Assert.False(merge.CanBuildMerge);
        await BindRuleRowAsync(shell, index, path);
        shell.WorkflowSession.RemoveGeneralMappingRow(merge.GeneralMergeMappings[index]);
        Assert.Equal(path, Assert.Single(merge.GeneralMergeMappings).FilePath);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Every refusal leaves the current rule and its file selections untouched.</summary>
    [AvaloniaTheory]
    [InlineData("{", "saved-rule.json.invalid", "RuleInvalid")]
    [InlineData("{\"schemaVersion\":\"3.0\",\"name\":\"Broken\",\"ic\":\"NT51926\",\"mode\":\"customized-merge\"," +
        "\"output\":{\"size\":\"0x10\",\"fill\":\"0xA5\"},\"copies\":5,\"scripts\":[]}",
        "saved-rule.v3.contract-invalid", "RuleInvalid")]
    [InlineData("{\"schemaVersion\":\"2.0\"}", "saved-rule.v2.unsupported", "RuleVersionTwo")]
    [InlineData("scripts", "saved-rule.scripts.unsupported", "check.py")]
    [InlineData("ic", "saved-rule.ic.mismatch", "NT51929")]
    public async Task RefusedOpenPreservesRowsAndCurrentRule(string input, string code, string detail)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(detail);
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("original.json", Encoding.UTF8.GetBytes(RuleJson))));
        string path = workspace.Write("input.bin", [1, 2, 3]);
        await BindRuleRowAsync(shell, 0, path);
        GeneralMergeMappingViewModel[] previous = [.. merge.GeneralMergeMappings];
        string json = input switch
        {
            "scripts" => RuleJson.Replace("[]", "[{\"name\":\"check.py\",\"sha256\":\"" + new string('a', 64) + "\"}]",
                StringComparison.Ordinal),
            "ic" => RuleJson.Replace("NT51926", "NT51929", StringComparison.Ordinal),
            _ => input,
        };
        string other = workspace.Write("other.json", Encoding.UTF8.GetBytes(json));
        Assert.False(await merge.OpenRuleAsync(other));
        Assert.Equal(code, merge.Issues.RuleIssueCode);
        string expected = code switch
        {
            "saved-rule.scripts.unsupported" => merge.Text.Format("RuleScriptsUnsupported", "other.json", detail),
            "saved-rule.ic.mismatch" => merge.Text.Format("RuleSelectIc", "other.json", detail, "NT51926"),
            _ => merge.Text.Format(detail, "other.json"),
        };
        Assert.Equal(expected, merge.Issues.RuleIssueMessage);
        Assert.Equal(3, expected.Split('\n').Length);
        // The code is one hover away (the card tooltip), not part of the visible sentence.
        Assert.DoesNotContain(code, merge.Issues.RuleIssueMessage, StringComparison.Ordinal);
        string location = code switch
        {
            "saved-rule.json.invalid" => Environment.NewLine + "$",
            "saved-rule.v3.contract-invalid" => Environment.NewLine + "$.copies",
            _ => string.Empty,
        };
        Assert.Equal(code + location, merge.Issues.RuleIssueTooltip);
        Assert.False(merge.Issues.HasGeneralMergeInitializerIssue);
        Assert.Equal(previous, merge.GeneralMergeMappings);
        Assert.Equal(path, previous[0].FilePath);
        Assert.Equal("NT51926", shell.WorkflowSession.SelectedIc);
        Assert.Equal("Two copies", merge.CurrentRuleName);
        Assert.True(merge.CanSaveRule);
    }

    /// <summary>Manual rows gain stable slots on save without persisting their paths.</summary>
    [AvaloniaFact]
    public async Task SaveAsSharesFilesDisambiguatesSlotsAndRoundTripsWithoutBindings()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        merge.GeneralMergeOutputLength = "0x10";
        merge.GeneralMergeOutputFillByte = "0xAD";
        string first = workspace.Write("a/_my file.bin", [1, 2, 3, 4]);
        string second = workspace.Write("b/myfile.bin", [4, 5, 6, 7]);
        string[] paths = [first, second, first, workspace.Write("資料.bin", [7, 8, 9, 10])];
        for (int i = 0; i < paths.Length; i++)
        {
            if (i > 0) { merge.AddGeneralMergeMapping(); }
            GeneralMergeMappingViewModel row = merge.GeneralMergeMappings[i];
            row.SourceStartAddress = "1";
            row.TargetStartAddress = $"0x{i * 4:X}";
            row.Length = "3";
            await BindRuleRowAsync(shell, i, paths[i]);
        }

        Assert.False(merge.CanSaveRule);
        Assert.True(merge.CanSaveRuleAs);
        string destination = workspace.PathFor("new-layout.json");
        Assert.True(await merge.SaveRuleAsAsync(destination));
        Assert.Equal("new-layout", merge.CurrentRuleName);
        Assert.True(merge.CanSaveRule);
        // The first and third rows were saved as one slot. On the page they still choose their BIN separately.
        await BindRuleRowAsync(shell, 2, second);
        Assert.Equal(first, merge.GeneralMergeMappings[0].FilePath);
        Assert.Equal(second, merge.GeneralMergeMappings[2].FilePath);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(await merge.OpenRuleAsync(destination));
        Assert.Equal("0x00010", merge.GeneralMergeOutputLength);
        Assert.Equal("0xAD", merge.GeneralMergeOutputFillByte);
        Assert.Equal(["myfile", "myfile-2", "myfile", "slot"], merge.GeneralMergeMappings.Select(row => row.DisplayName));
        Assert.All(merge.GeneralMergeMappings, (row, index) =>
        {
            Assert.False(row.HasFile);
            Assert.Equal("0x00001", row.SourceStartAddress);
            Assert.Equal($"0x{index * 4:X5}", row.TargetStartAddress);
            Assert.Equal("0x00003", row.Length);
        });
        merge.GeneralMergeOutputFillByte = "0xBC";
        Assert.True(await merge.SaveRuleAsync());
        Assert.True(await merge.OpenRuleAsync(destination));
        Assert.Equal("0xBC", merge.GeneralMergeOutputFillByte);
    }

    /// <summary>New rows keep separate slots and Save follows the successful Save As destination.</summary>
    [AvaloniaFact]
    public async Task SaveAsPreservesOpenedSlotsAndChangesTheNextSaveDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        string original = workspace.Write("original.json", Encoding.UTF8.GetBytes(RuleJson));
        Assert.True(await merge.OpenRuleAsync(original));
        Assert.True(await merge.SaveRuleAsync());
        Assert.True(await merge.OpenRuleAsync(original));
        Assert.Equal("Two copies", merge.CurrentRuleName);
        merge.AddGeneralMergeMapping();
        GeneralMergeMappingViewModel added = merge.GeneralMergeMappings[^1];
        added.TargetStartAddress = "0xE";
        added.Length = "1";
        await BindRuleRowAsync(shell, 2, workspace.Write("left.bin", [1]));
        Assert.Null(added.SlotName);
        Assert.False(merge.GeneralMergeMappings[0].HasFile);
        string destination = workspace.PathFor("edited.json");
        Assert.True(await merge.SaveRuleAsAsync(destination));
        Assert.Null(added.SlotName);
        merge.GeneralMergeOutputFillByte = "0xCD";
        Assert.True(await merge.SaveRuleAsync());
        Assert.True(await merge.OpenRuleAsync(original));
        Assert.Equal("0xA5", merge.GeneralMergeOutputFillByte);
        Assert.True(await merge.OpenRuleAsync(destination));
        Assert.Equal("edited", merge.CurrentRuleName);
        Assert.Equal("0xCD", merge.GeneralMergeOutputFillByte);
        Assert.Equal(["left", "right", "left-2"], merge.GeneralMergeMappings.Select(row => row.DisplayName));
    }

    /// <summary>An edit made while Save As is writing does not leave Save pointing at the original file.</summary>
    [AvaloniaFact]
    public async Task EditDuringSaveAsStillMovesTheSaveDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        byte[] originalBytes = Encoding.UTF8.GetBytes(RuleJson);
        string original = workspace.Write("original.json", originalBytes);
        Assert.True(await merge.OpenRuleAsync(original));
        string destination = workspace.PathFor("edited.json");

        Task<bool> saving = merge.SaveRuleAsAsync(destination);
        Assert.False(saving.IsCompleted);
        merge.GeneralMergeOutputFillByte = "0xCD";
        Assert.True(await saving);

        Assert.Equal("edited", merge.CurrentRuleName);
        Assert.True(await merge.SaveRuleAsync());
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(original, TestContext.Current.CancellationToken));
        Assert.True(await merge.OpenRuleAsync(destination));
        Assert.Equal("0xCD", merge.GeneralMergeOutputFillByte);
    }

    /// <summary>Removing every source during the first Save As does not adopt that destination afterwards.</summary>
    [AvaloniaFact]
    public async Task RemovingEverySourceDuringTheFirstSaveForgetsTheDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        GeneralMergeMappingViewModel first = Assert.Single(merge.GeneralMergeMappings);
        first.Length = "2";
        await BindRuleRowAsync(shell, 0, workspace.Write("left.bin", [1, 2, 3]));
        Assert.True(merge.CanSaveRuleAs);

        Task<bool> saving = merge.SaveRuleAsAsync(workspace.PathFor("first.json"));
        Assert.False(saving.IsCompleted);
        shell.WorkflowSession.RemoveGeneralMappingRow(first);
        Assert.True(await saving);

        Assert.Null(merge.CurrentRuleName);
        Assert.False(merge.CanSaveRule);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Save As requested while Save is still writing decides the next destination.</summary>
    [AvaloniaFact]
    public async Task SaveAsDuringSaveDecidesTheNextDestination()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("original.json", Encoding.UTF8.GetBytes(RuleJson))));

        Task<bool> save = merge.SaveRuleAsync();
        Task<bool> saveAs = merge.SaveRuleAsAsync(workspace.PathFor("second.json"));
        Assert.True(await save);
        Assert.True(await saveAs);

        Assert.Equal("second", merge.CurrentRuleName);
    }

    /// <summary>Removing every source starts a new layout, so Save no longer targets the opened file.</summary>
    [AvaloniaTheory]
    [InlineData("none")]
    [InlineData("empty")]
    [InlineData("selected")]
    public async Task RemovingEverySourceForgetsTheOpenedRule(string addedRow)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        string other = workspace.Write("other.bin", [1, 2, 3]);
        if (addedRow != "none")
        {
            merge.AddGeneralMergeMapping();
            if (addedRow == "selected") { await BindRuleRowAsync(shell, 2, other); }
        }

        shell.WorkflowSession.RemoveGeneralMappingRow(merge.GeneralMergeMappings[1]);
        Assert.Equal("Two copies", merge.CurrentRuleName);
        shell.WorkflowSession.RemoveGeneralMappingRow(merge.GeneralMergeMappings[0]);
        if (addedRow == "selected")
        {
            Assert.Equal("Two copies", merge.CurrentRuleName);
            shell.WorkflowSession.RemoveGeneralMappingRow(Assert.Single(merge.GeneralMergeMappings));
        }

        Assert.Null(merge.CurrentRuleName);
        GeneralMergeMappingViewModel fresh = Assert.Single(merge.GeneralMergeMappings);
        fresh.Length = "2";
        await BindRuleRowAsync(shell, 0, other);
        Assert.True(merge.CanSaveRuleAs);
        Assert.False(merge.CanSaveRule);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A rule states its own output size and fill, even when they equal the IC defaults.</summary>
    [AvaloniaFact]
    public async Task OpenedRuleKeepsItsSizeAndFillWhenTheIcChanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        string size = merge.GeneralMergeOutputLength;
        string fill = merge.GeneralMergeOutputFillByte;
        string json = RuleJson.Replace("0x10", size, StringComparison.Ordinal)
            .Replace("0xA5", fill, StringComparison.Ordinal);
        Assert.True(await merge.OpenRuleAsync(workspace.Write("defaults.json", Encoding.UTF8.GetBytes(json))));
        shell.WorkflowSession.SelectedIc = "NT51951";
        Assert.Equal(size, merge.GeneralMergeOutputLength);
        Assert.Equal(fill, merge.GeneralMergeOutputFillByte);

        // Without a rule, the same IC change replaces the default size.
        MainWindowViewModel manual = CreateRulePage();
        Assert.Equal(size, manual.Merge.GeneralMergeOutputLength);
        manual.WorkflowSession.SelectedIc = "NT51951";
        Assert.NotEqual(size, manual.Merge.GeneralMergeOutputLength);
    }

    /// <summary>Destination and layout refusals preserve existing files. Resets forget the rule path.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedSavePreservesDestinationAndResetForgetsRule(bool changeIc)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        byte[] original = Encoding.UTF8.GetBytes(RuleJson);
        string rule = workspace.Write("layout.json", original);
        Assert.True(await merge.OpenRuleAsync(rule));
        byte[] bytes = [9, 8, 7];
        string path = workspace.Write("selected.bin", bytes);
        await BindRuleRowAsync(shell, 0, path);
        Assert.False(await merge.SaveRuleAsAsync(path));
        Assert.Equal("saved-rule.destination.input", merge.Issues.RuleIssueCode);
        Assert.Equal(merge.Text.Format("RuleDestinationInput", "selected.bin"), merge.Issues.RuleIssueMessage);
        Assert.Equal("saved-rule.destination.input" + Environment.NewLine + path, merge.Issues.RuleIssueTooltip);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        merge.GeneralMergeOutputLength = "0x4";
        Assert.False(await merge.SaveRuleAsync());
        Assert.Equal(GeneralAuthoringIssueCodes.TargetOutOfBounds, merge.Issues.RuleIssueCode);
        Assert.Equal(original, await File.ReadAllBytesAsync(rule, TestContext.Current.CancellationToken));
        if (changeIc) { shell.WorkflowSession.SelectedIc = "NT51929"; }
        else { shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge); }
        Assert.False(merge.CanSaveRule);
        Assert.Null(merge.CurrentRuleName);
    }

    /// <summary>A destination that cannot be written shows one fixed sentence and no operating system text.</summary>
    [AvaloniaFact]
    public async Task FailedWriteShowsTheFixedSentenceWithoutSystemText()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        await BindRuleRowAsync(shell, 0, workspace.Write("selected.bin", [9, 8, 7]));
        string folder = Path.Combine(Path.GetDirectoryName(workspace.Write("probe.bin", [0]))!, "occupied");
        _ = Directory.CreateDirectory(folder);
        Assert.False(await merge.SaveRuleAsAsync(folder));
        Assert.Equal("saved-rule.write.failed", merge.Issues.RuleIssueCode);
        Assert.Equal(merge.Text.Format("RuleWriteFailed", "occupied"), merge.Issues.RuleIssueMessage);
        Assert.Equal("saved-rule.write.failed" + Environment.NewLine + folder, merge.Issues.RuleIssueTooltip);
    }
}
