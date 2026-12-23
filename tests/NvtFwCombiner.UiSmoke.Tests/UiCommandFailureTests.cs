using System.Diagnostics;
using System.Globalization;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>An exception that escapes a command is shown to the user and does not end the process.</summary>
public sealed class UiCommandFailureTests
{
    /// <summary>A failed run is reported and traced in full, releases the run, and the next run works.</summary>
    [AvaloniaFact]
    public async Task FailedAsyncCommandIsReportedAndTheRunCanBeRepeated()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-command-failure");
        FailOnceExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new FailOnceExecution(inner, new NotSupportedException("run broke")));
        await host.LoadStandardAsync();
        MainWindowViewModel shell = host.Shell;
        Assert.True(shell.Merge.PreviewMergeCommand.CanExecute(null));
        using StringWriter log = new(CultureInfo.InvariantCulture);
        using TextWriterTraceListener listener = new(log);
        _ = Trace.Listeners.Add(listener);
        try
        {
            // Invoke it as a button does: the command rethrows on the UI thread instead of handing back a task.
            ICommand preview = shell.Merge.PreviewMergeCommand;
            preview.Execute(null);
            await PumpUntilAsync(() => shell.Reports.HasReportToast);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }

        Assert.Equal("run broke", shell.Reports.ReportToastText);
        Assert.Contains("System.NotSupportedException: run broke", log.ToString(), StringComparison.Ordinal);
        Assert.Contains($"at {typeof(FailOnceExecution).FullName!.Replace('+', '.')}", log.ToString(), StringComparison.Ordinal);
        Assert.False(shell.RunSession.IsRunInProgress);
        Assert.True(shell.Merge.PreviewMergeCommand.CanExecute(null));

        await shell.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.Equal(2, execution!.Calls);
        Assert.False(shell.RunSession.IsRunInProgress);
    }

    /// <summary>A synchronous command pressed with the keyboard takes the same route.</summary>
    [AvaloniaFact]
    public async Task FailedSynchronousCommandFromAKeyPressIsReported()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-command-failure-sync");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            fileReveal: new BrokenRevealService());
        await host.LoadStandardAsync();
        Button reveal = host.Window.GetVisualDescendants().OfType<Button>().First(button =>
            button.IsEffectivelyVisible && ReferenceEquals(button.Command, host.Shell.RevealFileCommand));
        Assert.True(reveal.Focus());

        host.Press(PhysicalKey.Enter);

        Assert.Equal("reveal broke", host.Shell.Reports.ReportToastText);
        Assert.True(reveal.IsEffectivelyEnabled);
    }

    /// <summary>Work that no command raised, and running out of memory, still end the process as before.</summary>
    [AvaloniaFact]
    public async Task OtherFailuresAreNotHandled()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-command-failure-other");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);

        Dispatcher.UIThread.Post(static () => throw new InvalidOperationException("posted work broke"));
        _ = Assert.Throws<InvalidOperationException>(() => Dispatcher.UIThread.RunJobs());

        RelayCommand exhausted = new(static () => throw new InsufficientMemoryException("no memory"));
        Dispatcher.UIThread.Post(() => exhausted.Execute(null));
        _ = Assert.Throws<InsufficientMemoryException>(() => Dispatcher.UIThread.RunJobs());

        Assert.False(host.Shell.Reports.HasReportToast);
    }

    private static async Task PumpUntilAsync(Func<bool> condition)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        wait.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, wait.Token);
            Dispatcher.UIThread.RunJobs();
        }
    }

    internal sealed class FailOnceExecution(ICompositionExecution inner, Exception failure) : ICompositionExecution
    {
        internal int Calls { get; private set; }

        public ValueTask<CompositionRunOutcome> ExecuteAsync(
            AcceptedCompositionExecutionRequest request, CompositionRunProgressFeed progress,
            CancellationToken cancellationToken)
        {
            return ++Calls == 1 ? throw failure : inner.ExecuteAsync(request, progress, cancellationToken);
        }
    }

    private sealed class BrokenRevealService : IFileRevealService
    {
        public bool TryRevealFile(string? filePath)
        {
            throw new NotSupportedException("reveal broke");
        }
    }
}
