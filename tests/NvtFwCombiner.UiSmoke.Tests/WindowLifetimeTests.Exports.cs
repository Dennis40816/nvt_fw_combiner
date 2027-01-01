using System.Reflection;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class WindowLifetimeTests
{
    /// <summary>Saved Rule Save and Save As remain in the same window drain until completion or its deadline.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task WindowCloseDrainsRuleSaveUntilCompletionOrDeadline(bool saveAs, bool expireDeadline)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = workspace.Write("layout.json", Encoding.UTF8.GetBytes("""
            {"schemaVersion":"3.0","name":"Layout","ic":"NT51929","mode":"customized-merge",
             "output":{"size":"0x10","fill":"0xFF"},
             "copies":[{"from":"input","at":"0x0","to":"0x0","length":"0x1"}],"scripts":[]}
            """));
        string destination = saveAs ? workspace.PathFor("copy.json") : rule;
        string oldRule = File.ReadAllText(rule);
        PresentationHostServices original = await ReportControlTestHost.CreateServicesAsync(workspace, writableFile: destination);
        ILocalFileStore localFiles = DispatchProxy.Create<ILocalFileStore, DelayedRuleFiles>();
        DelayedRuleFiles files = (DelayedRuleFiles)localFiles;
        files.Inner = original.LocalFiles;
        files.Destination = destination;
        PresentationHostServices services = new(original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter, original.RawBinaryEditorFileSessions,
            original.CanonicalCatalogLoader, original.ExternalEnvironmentLoader, localFiles, original.LocalStateDirectory);
        using MainWindow window = new(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        Assert.True(await shell.Merge.OpenRuleAsync(rule));
        shell.Merge.GeneralMergeMappings[0].TargetStartAddress = "0x00001";
        Dispatcher.UIThread.RunJobs();
        GeneralMergeSources card = Assert.Single(window.GetVisualDescendants().OfType<GeneralMergeSources>(),
            static card => card.IsEffectivelyVisible);
        card.PickSaveRuleAsync = (_, _, _) => Task.FromResult<string?>(destination);
        TaskCompletionSource published = new(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.Merge.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(shell.Merge.CurrentRuleName)) { _ = published.TrySetResult(); }
        };
        Button button = card.FindControl<Button>("SaveRuleButton")!;
        MenuFlyout menu = Assert.IsType<MenuFlyout>(button.Flyout);
        MenuItem item = menu.Items.Cast<MenuItem>().ElementAt(saveAs ? 1 : 0);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await files.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        TaskCompletionSource deadline = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.CloseDeadlineFactory = _ => deadline.Task;
        try
        {
            window.Close();
            if (shell.Navigation.IsExitConfirmationOpen)
            {
                shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            }
            Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
            Assert.False(window.CloseAttempt.IsCompleted);
            Assert.Equal(saveAs ? null : oldRule, File.Exists(destination) ? File.ReadAllText(destination) : null);
            if (expireDeadline)
            {
                deadline.SetResult();
                await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.False(published.Task.IsCompleted);
            }
            files.Release.SetResult();
            await published.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(WindowClosePhase.Closed, window.ClosePhase);
            Assert.NotEqual(oldRule, File.ReadAllText(destination));
        }
        finally
        {
            _ = files.Release.TrySetResult();
            // WhenAny, so that a write which never publishes does not hide the first failed assertion.
            _ = await Task.WhenAny(published.Task, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            _ = deadline.TrySetResult();
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1852:Seal internal types",
        Justification = "DispatchProxy generates a derived type at runtime.")]
    internal class DelayedRuleFiles : DispatchProxy
    {
        internal ILocalFileStore Inner { get; set; } = null!;
        internal string Destination { get; set; } = "";
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2012:Use ValueTasks correctly",
            Justification = "The proxy returns the boxed ValueTask to its caller, which awaits it once.")]
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod!.Name == nameof(ILocalFileStore.WriteAsync) && Equals(args![0], Destination)
                ? WriteAsync((string)args[0]!, (ReadOnlyMemory<byte>)args[1]!, (CancellationToken)args[2]!)
                : targetMethod.Invoke(Inner, args);
        }

        private async ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            Entered.SetResult();
            await Release.Task;
            await Inner.WriteAsync(path, bytes, cancellationToken);
        }
    }
}
