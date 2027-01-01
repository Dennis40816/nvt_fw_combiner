using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class HexEditorLoadOrderingTests
{
    /// <summary>A failed pending export still reports its error after further edits.</summary>
    [AvaloniaFact]
    public async Task FailedSaveAfterFurtherEditsShowsFailureAndKeepsEdits()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x20]);
        string destination = workspace.Write("existing.bin", [0x33]);
        CommitDelayedFiles files = new() { DelaySaveWrite = true };
        HexEditorWorkspaceViewModel editor = new(ShellTextResources.For(ShellLanguage.English), files);
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0);
        Task saving = editor.SaveAsAsync(destination, TestContext.Current.CancellationToken);
        await files.SaveCommitted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(1);
        files.ReleaseSave.SetResult();
        await saving;

        Assert.Equal([0x33], File.ReadAllBytes(destination));
        Assert.Equal([0xFF, 0xFF], editor.ViewportSnapshot.Rows[0].Cells.Select(cell => cell.PrimaryValue));
        Assert.True(editor.HasUnsavedChanges);
        Assert.Equal(editor.Text.FormatInvariant("HexEditorOutputExistsDetail", "existing.bin", "source.bin"), editor.EditorStatus);
    }

    /// <summary>The actual Hex export modal participates in the existing bounded window drain.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WindowCloseDrainsHexExportUntilCompletionOrDeadline(bool expireDeadline)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x20]);
        string destination = workspace.PathFor("edited.bin");
        PresentationHostServices original = await ReportControlTestHost.CreateServicesAsync(workspace);
        CommitDelayedFiles files = new() { DelaySaveWrite = true };
        PresentationHostServices services = new(original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter, files,
            original.CanonicalCatalogLoader, original.ExternalEnvironmentLoader, original.LocalFiles, original.LocalStateDirectory);
        using MainWindow window = new(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.ShowHexEditorCommand.Execute(null);
        HexEditorWorkspaceViewModel editor = shell.HexEditorWorkspace;
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0);
        editor.RequestSaveCommand.Execute(null);
        HexEditorSaveModal modal = new() { DataContext = editor };
        Task saving = modal.ConfirmSaveWithPickerAsync(() => Task.FromResult<string?>(destination));
        await files.SaveCommitted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        TaskCompletionSource deadline = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.CloseDeadlineFactory = _ => deadline.Task;
        try
        {
            window.Close();
            Assert.True(shell.Navigation.IsExitConfirmationOpen);
            TestContext.Current.TestOutputHelper!.WriteLine(shell.Navigation.ConfirmationTitle + "\n" + shell.Navigation.ConfirmationDetail);
            shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
            Assert.False(window.CloseAttempt.IsCompleted);
            Assert.False(File.Exists(destination));
            if (expireDeadline)
            {
                deadline.SetResult();
                await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.False(saving.IsCompleted);
            }
            files.ReleaseSave.SetResult();
            await saving;
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(WindowClosePhase.Closed, window.ClosePhase);
            Assert.Equal([0xFF, 0x20], File.ReadAllBytes(destination));
        }
        finally
        {
            _ = files.ReleaseSave.TrySetResult();
            await saving;
            _ = deadline.TrySetResult();
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
