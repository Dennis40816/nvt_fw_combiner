using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>Captures the same synthetic trash contexts before and after the shared icon change.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TrashContextsCapture(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("trash-capture");
        string theme = dark ? "dark" : "light";
        await using (MergeOutputLayoutTestHost settings = await HostAsync(workspace, new RecordingCatalog(),
            dark: dark, interpreterSettings: new RecordingInterpreterSettings()))
        {
            settings.Window.Classes.Add("reducedMotion");
            ScriptSettingsViewModel scripts = await SelectScriptsAsync(settings);
            settings.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
            await scripts.InterpreterEditor.LoadCommand.ExecutionTask!;
            settings.Render();
            ScriptInterpretersPage page = Assert.Single(settings.Window.GetVisualDescendants()
                .OfType<ScriptInterpretersPage>(), control => control.IsEffectivelyVisible);
            Assert.True(page.FindControl<Button>("PythonClearAction")!.IsEffectivelyEnabled);
            Assert.False(page.FindControl<Button>("PowerShellClearAction")!.IsEffectivelyEnabled);
            settings.Capture($"trash-interpreters-{theme}");
            TrashIconTestAssertions.States(page.FindControl<Button>("PythonClearAction")!, settings.Render, 17);
            TrashIconTestAssertions.States(page.FindControl<Button>("PowerShellClearAction")!, settings.Render, 17);
            scripts.InterpreterEditor.PowerShellPath = @"C:\example\pwsh.exe";
            scripts.InterpreterEditor.PythonPath = string.Empty;
            settings.Render();
            Assert.True(page.FindControl<Button>("PowerShellClearAction")!.IsEffectivelyEnabled);
            Assert.False(page.FindControl<Button>("PythonClearAction")!.IsEffectivelyEnabled);
            TrashIconTestAssertions.States(page.FindControl<Button>("PowerShellClearAction")!, settings.Render, 17);
            TrashIconTestAssertions.States(page.FindControl<Button>("PythonClearAction")!, settings.Render, 17);
        }

        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        host.Window.Classes.Add("reducedMotion");
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeSlots.First();
        await host.Shell.WorkflowSession.SetSlotFileAsync(slot.SlotId,
            workspace.Write("synthetic.bin", new byte[0x40000]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.False(string.IsNullOrEmpty(slot.FilePath));
        host.Capture($"trash-slot-{theme}");
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            control => ReferenceEquals(control.DataContext, slot));
        TrashIconTestAssertions.States(card.FindControl<Button>("ClearButton")!, host.Render, 17);
        host.Shell.WorkflowSession.ClearSlotFileCommand.Execute(slot.SlotId);
        host.Render();
        Assert.False(card.FindControl<Button>("ClearButton")!.IsEffectivelyEnabled);
        host.Capture($"trash-slot-empty-{theme}");
        TrashIconTestAssertions.States(card.FindControl<Button>("ClearButton")!, host.Render, 17);
        await host.Shell.WorkflowSession.SetSlotFileAsync(slot.SlotId,
            workspace.PathFor("synthetic.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        host.Shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "trash-synthetic"), "synthetic.json");
        host.Shell.Reports.ShowReportHistoryCommand.Execute(null);
        host.Render();
        ReportHistoryEntryViewModel entry = Assert.Single(host.Shell.Reports.ReportHistoryEntries);
        host.Capture($"trash-history-{theme}");
        Button historyTrash = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => ReferenceEquals(button.DataContext, entry) && button.Classes.Contains("slotClearAction"));
        TrashIconTestAssertions.States(historyTrash, host.Render, 12);
    }
}
