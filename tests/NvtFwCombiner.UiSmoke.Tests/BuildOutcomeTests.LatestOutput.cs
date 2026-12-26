using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class BuildOutcomeTests
{
    /// <summary>The rail command retains the last committed path after dismissal and reports failures in the shell.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LatestOutputRevealUsesRetainedPathAndFailureToast(bool success, bool dismissToast)
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "latest.bin");
        RecordingFileRevealService reveal = new(result: success);
        MainWindowViewModel shell = CreateFileRevealViewModel(reveal);
        shell.ShowMergeCommand.Execute(null);
        Assert.False(shell.BuildResult.RevealOutputCommand.CanExecute(null));
        Assert.True(shell.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        if (dismissToast)
        {
            shell.Reports.DismissReportToastCommand.Execute(null);
        }
        Assert.True(shell.BuildResult.RevealOutputCommand.CanExecute(null));

        BuildActions actions = new() { DataContext = shell };
        Window window = new() { Width = 400, Height = 400, Content = actions };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Button folder = actions.FindControl<Button>("LatestOutputButton")!;
            Assert.True(folder.IsEffectivelyVisible);
            Assert.Same(shell.BuildResult.RevealOutputCommand, folder.Command);
            Assert.True(folder.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal([outputPath], reveal.Paths);
            // Formerly the live completion notice hid the rail and routed failure to its inline error.
            // Exact-path forwarding after dismissal already worked; these cases preserve that behavior too.
            Assert.Equal(success && !dismissToast, BuildOutcomeTests.HasCompletionToast(shell));
            Assert.Equal(!success || !dismissToast, shell.Reports.HasReportToast);
            if (!success)
            {
                Assert.Equal(shell.Text.FileRevealFailedTitle, shell.Reports.ShellToastTitle);
                Assert.Equal(shell.Text.FormatFileRevealFailedDetail("latest.bin"), shell.Reports.ReportToastText);
                Assert.Equal(outputPath, shell.Reports.ReportToast.Diagnostic);
            }
        }
        finally
        {
            window.Close();
        }
    }
}
