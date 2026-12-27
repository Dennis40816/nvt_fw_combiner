using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>History confirmation retains one pending action and bilingual copy.</summary>
public sealed class ReportHistoryConfirmationTests
{
    /// <summary>The existing resource owner supplies precise single-entry and all-entry confirmation text.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoryConfirmationCopyIsLocalized(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        Assert.Equal(chinese ? "回到報告" : "Back to report", text.BackToReportLabel);
        Assert.Equal(chinese ? "儲存報告" : "Save report", text.SaveReportLabel);
        Assert.Equal(chinese ? "關閉報告" : "Close report", text.CloseReportTooltip);
        Assert.Equal(chinese ? "原始報告 JSON" : "Raw report JSON", text.RawReportTitle);
        Assert.Equal(chinese ? "報告檔案" : "Report file", text.ReportFileLabel);
        Assert.Equal(chinese ? "刪除這筆報告？" : "Delete this report?", text.DeleteHistoryTitle);
        Assert.Equal(chinese ? "清除全部報告？" : "Clear all reports?", text.ClearHistoryTitle);
        // Previously the confirmation described file retention without asking the user to check the report facts.
        Assert.Equal(chinese ? "請核對此報告的日期、類型與 IC，再移除歷史紀錄。"
            : "Review this report's date, type, and IC before removing its history entry.", text.DeleteHistoryDetail);
        Assert.Equal(chinese ? "只移除全部歷史紀錄。報告檔與輸出檔不會刪除。"
            : "This removes all history entries. Report files and output files are not deleted.", text.ClearHistoryDetail);
    }

    /// <summary>Clear all cannot replace an already pending single-entry deletion.</summary>
    [Fact]
    public void ClearAllKeepsPendingSingleEntryDeletion()
    {
        var reports = new ReportPresentationViewModel(() => ShellTextResources.For(ShellLanguage.English), static () => { });
        reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "first"), "first.json");
        reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "second"), "second.json");
        ReportHistoryEntryViewModel entry = reports.ReportHistoryEntries[0];
        ReportHistoryEntryViewModel retained = reports.ReportHistoryEntries[1];
        reports.RequestReportHistoryDeletionCommand.Execute(entry);
        reports.ClearReportHistoryCommand.Execute(null);
        Assert.Same(entry, reports.PendingHistoryDeletion);
        Assert.Equal("Delete this report?", reports.HistoryDeletionTitle);
        Assert.Equal("Delete", reports.HistoryDeletionConfirmLabel);
        Assert.Equal(2, reports.ReportHistoryCount);
        reports.ConfirmReportHistoryDeletionCommand.Execute(null);
        Assert.Same(retained, Assert.Single(reports.ReportHistoryEntries));
    }

    /// <summary>Closing the Report modal cancels clear all; a later stale confirmation is inert.</summary>
    [Fact]
    public void ClosingReportCancelsClearAll()
    {
        var reports = new ReportPresentationViewModel(() => ShellTextResources.For(ShellLanguage.English), static () => { });
        reports.LoadReportJson(ReportJsonSamples.Succeeded(), "report.json");
        IReadOnlyList<ReportHistorySnapshot> expected = reports.ExportReportHistory();
        reports.ClearReportHistoryCommand.Execute(null);
        Assert.True(reports.IsHistoryDeleteConfirmationOpen);
        reports.CloseReportCommand.Execute(null);
        Assert.False(reports.IsHistoryDeleteConfirmationOpen);
        reports.ConfirmReportHistoryDeletionCommand.Execute(null);
        Assert.Equal(expected, reports.ExportReportHistory());
    }

    /// <summary>Deleting after retranslation still removes only the selected entry and leaves the source and output intact.</summary>
    [Fact]
    public async Task LanguageChangeKeepsDeletionAttachedToTheSameHistoryEntry()
    {
        using var workspace = TempWorkspace.Create("history-delete-language");
        string json = ReportJsonSamples.Succeeded(experienceId: "customized-merge", outputFileName: "output.bin", outputSize: 2, committed: true);
        string source = workspace.Write("report.json", System.Text.Encoding.UTF8.GetBytes(json));
        byte[] outputBytes = [0x10, 0x20];
        string output = workspace.Write("output.bin", outputBytes);
        var text = ShellTextResources.For(ShellLanguage.English);
        ReportPresentationViewModel reports = new(() => text, static () => { });
        _ = await reports.LoadReportHistoryAsync(_ => Task.FromResult<IReadOnlyList<ReportHistorySnapshot>>([
            new(source, json, output),
            new("retained.json", ReportJsonSamples.Succeeded(runId: "retained"), string.Empty),
        ]), TestContext.Current.CancellationToken);
        ReportHistoryEntryViewModel pending = reports.ReportHistoryEntries[0];
        // Preservation: the fixture associates the output with the actual entry being removed.
        Assert.Equal(output, pending.ArtifactPath);
        reports.RequestReportHistoryDeletionCommand.Execute(pending);
        text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        reports.ApplyLanguageChanged();
        await (reports.RelocalizationTask ?? Task.CompletedTask);

        // Previously the confirmation retained the old object while localization replaced the collection entry.
        Assert.Same(reports.ReportHistoryEntries[0], reports.PendingHistoryDeletion);
        Assert.NotSame(pending, reports.PendingHistoryDeletion);
        Assert.Equal("Customized Merge", reports.PendingHistoryDeletion!.RunType);
        reports.ConfirmReportHistoryDeletionCommand.Execute(null);
        // Previously removal after the language switch found no matching object and left both entries behind.
        Assert.Equal("retained.json", Assert.Single(reports.ReportHistoryEntries).SourceName);
        // Preservation: deletion must not modify the loaded report or the actual report and output files.
        Assert.Equal(json, reports.LoadedReportJson);
        Assert.Equal(json, await File.ReadAllTextAsync(source, System.Text.Encoding.UTF8, TestContext.Current.CancellationToken));
        Assert.Equal(outputBytes, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>Clear all cannot open a confirmation without history.</summary>
    [Fact]
    public void EmptyHistoryDoesNotOpenClearConfirmation()
    {
        var reports = new ReportPresentationViewModel(() => ShellTextResources.For(ShellLanguage.English), static () => { });
        Assert.False(reports.ClearReportHistoryCommand.CanExecute(null));
        reports.ClearReportHistoryCommand.Execute(null);
        Assert.False(reports.IsHistoryDeleteConfirmationOpen);
        Assert.False(reports.IsReportModalOpen);
    }
}
