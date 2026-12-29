using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Nvt.Core.Launcher.Recovery;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
    /// <summary>A failed recovery keeps the folder in the page text and its full path in the message tip.</summary>
    [AvaloniaTheory]
    [InlineData(ManagedSetupRecoveryExecutionOutcome.PermissionDenied, "Recovery cannot access this folder.\nAllow access to the installation folder and try again.")]
    [InlineData(ManagedSetupRecoveryExecutionOutcome.ManualInterventionRequired, "Recovery needs assistance.\nContact support before trying recovery again.")]
    [InlineData(ManagedSetupRecoveryExecutionOutcome.SourceChanged, "Recovery did not finish.\nClose Setup and reopen the Launcher to check recovery.")]
    public async Task RecoveryFailureNamesItsExistingFolder(ManagedSetupRecoveryExecutionOutcome outcome, string expected)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        await InterruptBeforeBootstrapAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        ManagedDistributionLauncherRecoverySession original = Assert.IsType<ManagedDistributionLauncherRecoverySession>(entry.Recovery);
        ManagedSetupRecoveryDiagnosis diagnosis = await original.DiagnoseAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(diagnosis.Plan);
        ManagedDistributionLauncherRecoverySession recovery = new(host.ManagedRoot, original.StateReader,
            (_, _) => ValueTask.FromResult(diagnosis),
            (_, _, _, _) => ValueTask.FromResult(new ManagedSetupRecoveryExecutionResult(outcome)),
            _ => throw new NotSupportedException());
        using LauncherWindow window = new(entry with { Recovery = recovery }, host.ManagedRoot, static _ => { });
        Button primary = await WaitForActionAsync(window, window.Show);

        _ = await WaitForActionAsync(window, () => primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));

        string suffix = Path.Combine(Path.GetFileName(workspace.Root), "NvtFwCombiner");
        TextBlock text = window.FindControl<TextBlock>("OutcomeText")!;
        Assert.Equal(expected, text.Text);
        Assert.Contains($"Folder: {suffix}", window.FindControl<TextBlock>("RecoveryIntroText")!.Text, StringComparison.Ordinal);
        Assert.Equal(host.ManagedRoot, ToolTip.GetTip(text));
        window.Close();
    }
}
