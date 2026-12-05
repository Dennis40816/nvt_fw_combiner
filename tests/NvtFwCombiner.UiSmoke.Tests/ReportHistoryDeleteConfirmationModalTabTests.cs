using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real keyboard input stays in the active history deletion confirmation.</summary>
public sealed class ReportHistoryDeleteConfirmationModalTabTests
{
    /// <summary>Both deletion modes cycle the visible actions and retain safe entry and cancellation focus.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task TabCyclesConfirmationActionsAndCancellationRestoresTrigger(bool clearAll, bool reverse)
    {
        using var workspace = TempWorkspace.Create("history-confirmation-tab");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "older"), "older.json");
            shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "current"), "current.json");
            IReadOnlyList<ReportHistorySnapshot> history = shell.Reports.ExportReportHistory();
            string report = shell.Reports.LoadedReportJson;
            ReportHistoryEntryViewModel entry = shell.Reports.ReportHistoryEntries[0];
            shell.Reports.ShowReportHistoryCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            ReportModal reportModal = Assert.Single(window.GetVisualDescendants().OfType<ReportModal>(),
                candidate => candidate.IsEffectivelyVisible);
            int reportTabEvents = 0;
            reportModal.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Tab && args.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
                {
                    reportTabEvents++;
                }
            };
            Button trigger = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && (clearAll
                    ? ReferenceEquals(button.Command, shell.Reports.ClearReportHistoryCommand)
                    : ReferenceEquals(button.Command, shell.Reports.RequestReportHistoryDeletionCommand) &&
                      ReferenceEquals(button.DataContext, entry)));

            for (int opening = 0; opening < 2; opening++)
            {
                Assert.True(trigger.Focus(NavigationMethod.Tab));
                Press(window, Key.Enter, PhysicalKey.Enter);
                Assert.True(shell.Reports.IsHistoryDeleteConfirmationOpen);
                Assert.Equal(clearAll, shell.Reports.IsClearAllHistoryDeletionPending);
                Assert.Same(clearAll ? null : entry, shell.Reports.PendingHistoryDeletion);
                ReportHistoryDeleteConfirmationModal modal = Assert.Single(
                    window.GetVisualDescendants().OfType<ReportHistoryDeleteConfirmationModal>(),
                    candidate => candidate.IsEffectivelyVisible);
                Button cancel = modal.FindControl<Button>("CancelButton")!;
                Button delete = modal.FindControl<Button>("DeleteButton")!;
                Assert.Same(cancel, window.FocusManager!.GetFocusedElement());
                Assert.DoesNotContain(":focus-visible", cancel.Classes);

                bool? ctrlTabHandled = null;
                void ObserveCtrlTab(object? sender, KeyEventArgs args)
                {
                    ctrlTabHandled = args.Handled;
                }
                modal.AddHandler(InputElement.KeyDownEvent, ObserveCtrlTab, handledEventsToo: true);
                Press(window, Key.Tab, PhysicalKey.Tab, RawInputModifiers.Control);
                modal.RemoveHandler(InputElement.KeyDownEvent, ObserveCtrlTab);
                Assert.False(ctrlTabHandled);
                Assert.True(cancel.Focus(NavigationMethod.Tab));

                for (int step = 0; step < 6; step++)
                {
                    Press(window, Key.Tab, PhysicalKey.Tab, reverse ? RawInputModifiers.Shift : RawInputModifiers.None);
                    Assert.Same(step % 2 == 0 ? delete : cancel, window.FocusManager.GetFocusedElement());
                    Assert.Equal(0, reportTabEvents);
                }
                Press(window, Key.Tab, PhysicalKey.Tab, reverse ? RawInputModifiers.None : RawInputModifiers.Shift);
                Assert.Same(delete, window.FocusManager.GetFocusedElement());
                if (opening == 0)
                {
                    Press(window, Key.Escape, PhysicalKey.Escape);
                }
                else
                {
                    Press(window, Key.Tab, PhysicalKey.Tab);
                    Assert.Same(cancel, window.FocusManager.GetFocusedElement());
                    Press(window, Key.Space, PhysicalKey.Space);
                }

                Assert.False(shell.Reports.IsHistoryDeleteConfirmationOpen);
                Assert.True(shell.Reports.IsReportHistoryViewOpen);
                Assert.Same(trigger, window.FocusManager.GetFocusedElement());
                Assert.Contains(":focus-visible", trigger.Classes);
                Assert.Equal(history, shell.Reports.ExportReportHistory());
                Assert.Equal(report, shell.Reports.LoadedReportJson);
            }
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>Confirmation shows existing date, type and IC instead of internal titles in both languages and themes.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, "complete")]
    [InlineData(true, false, "complete")]
    [InlineData(false, true, "complete")]
    [InlineData(true, true, "complete")]
    [InlineData(false, false, "incomplete")]
    [InlineData(true, false, "incomplete")]
    [InlineData(false, true, "incomplete")]
    [InlineData(true, true, "incomplete")]
    [InlineData(false, false, "error")]
    [InlineData(true, false, "error")]
    [InlineData(false, true, "error")]
    [InlineData(true, true, "error")]
    public async Task ConfirmationShowsReportFactsBeforeDeletion(bool chinese, bool dark, string kind)
    {
        using TempWorkspace workspace = TempWorkspace.Create("history-confirmation-content");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 980, 640, dark, chinese);
        ReportPresentationViewModel reports = host.Shell.Reports;
        if (kind == "error")
        {
            reports.LoadReportError("unreadable.json", "The report source is unavailable.");
        }
        else
        {
            reports.LoadReportJson(kind == "incomplete" ? "{}" :
                ReportJsonSamples.Succeeded(experienceId: "general-merge"), "report.json");
        }
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        ReportHistoryEntryViewModel entry = reports.ReportHistoryEntries[0];
        reports.RequestReportHistoryDeletionCommand.Execute(entry);
        host.Render();
        host.Capture($"report-delete-{kind}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");

        for (int language = 0; language < 3; language++)
        {
            bool translatedChinese = language == 1 ? !chinese : chinese;
            if (language > 0)
            {
                host.Shell.SelectedLanguage = translatedChinese ? "Traditional Chinese" : "English";
                await (reports.RelocalizationTask ?? Task.CompletedTask);
                host.Render();
            }
            ReportHistoryDeleteConfirmationModal modal = host.Window.GetVisualDescendants()
                .OfType<ReportHistoryDeleteConfirmationModal>().Single(control => control.IsEffectivelyVisible);
            string[] visible = [.. modal.GetVisualDescendants().OfType<TextBlock>()
                .Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Empty)];
            // Previously the modal had only sequence and raw title; all of these fact and guidance checks fail.
            Assert.Contains(translatedChinese ? "請核對此報告的日期、類型與 IC，再移除歷史紀錄。"
                : "Review this report's date, type, and IC before removing its history entry.", visible);
            ReportHistoryEntryViewModel current = reports.ReportHistoryEntries[0];
            Assert.Contains(current.RunDate, visible);
            Assert.Contains(current.RunType, visible);
            Assert.Contains(current.Ic, visible);
            Assert.DoesNotContain(entry.Title, visible);
            // Preservation: the dialog still enters on Cancel and exposes the same two actions.
            Assert.True(modal.FindControl<Button>("CancelButton")!.IsFocused);
            Assert.Equal(translatedChinese ? "刪除" : "Delete", modal.FindControl<Button>("DeleteButton")!.Content);
        }
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey,
        RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, physicalKey, null);
        window.KeyRelease(key, modifiers, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }
}
