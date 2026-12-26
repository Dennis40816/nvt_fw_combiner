using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
    /// <summary>A chosen root reaches READY on installation and is selected from saved state on the next entry.</summary>
    [AvaloniaFact]
    public async Task ChosenInstallRootStartsFirstTimeAndFromSavedState()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        UpdateCatalogVersionSnapshot package = await PrepareMediaAsync(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;
        string chosenRoot = workspace.PathFor("chosen/NvtFwCombiner");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(chosenRoot)!);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        Assert.Equal(ManagedLauncherEntryOutcome.SetupRequired, entry.Entry?.Outcome);
        Assert.NotNull(entry.Setup);
        ManagedFirstInstallationPlanResult prepared = await entry.Setup.PrepareAsync(chosenRoot, token);
        Assert.True(prepared.IsReady, prepared.Outcome.ToString());
        Assert.Equal(chosenRoot, prepared.Plan!.ManagedRoot);
        const string behavior = "NVT_READY_PROBE_BEHAVIOR";
        string? previous = Environment.GetEnvironmentVariable(behavior);
        try
        {
            Environment.SetEnvironmentVariable(behavior, "setup-ready");
            ManagedFirstInstallationResult installed = await entry.Setup.InstallAndLaunchAsync(prepared.Plan, token);
            Assert.Equal(ManagedFirstInstallationOutcome.Completed, installed.Outcome);
            Assert.Null(installed.LaunchFailure);
            Assert.Equal(chosenRoot, installed.ManagedRoot);
            var stateStore = new JsonVersionManagerStateStore(host.StatePath);
            Nvt.Core.Launcher.Activation.VersionManagerStateLoadResult saved = await stateStore.LoadAsync(token);
            Assert.True(saved.IsSuccess, saved.Issue.ToString());
            ManagedVersionAdmission expected = new(package.Version, package.Identity, package.ReleaseManifestSha256);
            Assert.True(ManagedVersionSeedPolicy.IsCanonicalBoundFirstRunState(
                saved.State!, chosenRoot, expected));
            byte[] savedBytes = File.ReadAllBytes(host.StatePath);
            Assert.False(Directory.Exists(host.ManagedRoot));
            Assert.False(File.Exists(FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(chosenRoot)));

            using ManagedDistributionLauncherHostServices nextHost = CreateHost(workspace);
            ManagedDistributionLauncherHostResult next = await nextHost.RunAsync(token);
            Assert.Equal(ManagedLauncherEntryOutcome.LaunchInstalled, next.Entry?.Outcome);
            Assert.Equal(chosenRoot, next.Entry?.ManagedRoot);
            Assert.Null(next.Setup);
            Assert.Null(next.Recovery);
            Assert.Equal(savedBytes, File.ReadAllBytes(host.StatePath));
        }
        finally
        {
            Environment.SetEnvironmentVariable(behavior, previous);
        }
    }

    /// <summary>The folder picker passes the chosen parent's managed child to the reviewed installation plan.</summary>
    [AvaloniaFact]
    public async Task FolderPickerSelectionReachesInstallationPlan()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        string chosen = workspace.PathFor("chosen");
        _ = Directory.CreateDirectory(chosen);
        using LauncherWindow window = new(entry, host.ManagedRoot, static _ => { });
        _ = await WaitForActionAsync(window, window.Show);
        using Avalonia.Platform.Storage.IStorageFolder folder = DispatchProxy.Create<Avalonia.Platform.Storage.IStorageFolder, RunReportsListTests.ReportStorageProxy>();
        ((RunReportsListTests.ReportStorageProxy)folder).Call = (method, _) => method switch
        {
            "get_Path" => new Uri(chosen),
            "Dispose" => null,
            _ => throw new NotSupportedException(method),
        };
        FirmwareBrowseProcessSmokeTests.StorageProviderProxy picker = FirmwareBrowseProcessSmokeTests.SetFilePicker(window, []);
        picker.FolderResults = [folder];

        _ = await WaitForActionAsync(window,
            () => window.FindControl<Button>("EditLocationButton")!.RaiseEvent(new(Button.ClickEvent)));

        FieldInfo? planField = typeof(LauncherWindow).GetField("_installationPlan", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(planField);
        ManagedFirstInstallationPlan plan = Assert.IsType<ManagedFirstInstallationPlan>(planField.GetValue(window));
        Assert.Equal(Path.Combine(chosen, "NvtFwCombiner"), plan.ManagedRoot);
        Assert.Equal(plan.ManagedRoot, window.FindControl<TextBlock>("InstallLocationText")!.Text);
        window.Close();
    }
}
