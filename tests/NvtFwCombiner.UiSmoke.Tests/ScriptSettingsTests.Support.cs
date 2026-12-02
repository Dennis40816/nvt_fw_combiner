using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Styling;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The returned existing host owns the window and disposes it in DisposeAsync.")]
    private static async Task<MergeOutputLayoutTestHost> HostAsync(TempWorkspace workspace,
        IUserScriptCatalog? catalog = null, int width = 1440, int height = 900, bool dark = false, bool chinese = false)
    {
        PresentationHostServices services = await ReportControlTestHost.CreateServicesAsync(workspace);
        PresentationHostServices staged = new(services.Composition, services.FileReveal, services.SupportMatrix,
            services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
            services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader, services.LocalFiles,
            services.LocalStateDirectory, services.VersionManagement, services.ManagedApplicationStartup,
            services.StableLauncherHandoff, services.EventBufferFormatConfigurationSessionFactory,
            services.ToolchainRuntimeConfigurationSessionFactory, userScriptCatalog: catalog);
        MainWindow? window = null;
        try
        {
            window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, staged, ShellPreferenceSnapshot.Default)
            {
                Width = width,
                Height = height,
                WindowState = WindowState.Normal,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            };
            // Reuse the production-window lifetime, renderer and Capture; no Merge workflow is loaded.
            MergeOutputLayoutTestHost host = new(window);
            window.Show();
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            host.Shell.IsReducedMotionEnabled = true;
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Shell.SelectedTheme = dark ? "Dark" : "Light";
            host.Shell.OpenSettingsCommand.Execute(null);
            // Opening Settings reloads saved preferences; capture the explicitly requested theme.
            host.Shell.SelectedTheme = dark ? "Dark" : "Light";
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            host.Render();
            window = null;
            return host;
        }
        finally
        {
            if (window is not null)
            {
                await ReportControlTestHost.CloseAndFlushAsync(window);
                window.Dispose();
            }
        }
    }

    private static async Task<ScriptSettingsViewModel> SelectScriptsAsync(MergeOutputLayoutTestHost host)
    {
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Scripts);
        ScriptSettingsViewModel vm = Assert.IsType<ScriptSettingsViewModel>(host.Shell.Settings.Scripts);
        await vm.LoadCommand.ExecutionTask!;
        host.Render();
        return vm;
    }

    private static ScriptSettingsViewModel Model(IUserScriptCatalog catalog)
    {
        return new ScriptSettingsViewModel(catalog, () => ShellTextResources.For(ShellLanguage.English));
    }

    private static async Task<UserScriptCatalogSnapshot> SnapshotAsync(IUserScriptCatalog catalog)
    {
        return Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.ReadCatalogAsync(
            [], TestContext.Current.CancellationToken)).Snapshot;
    }

    // Delegates all catalog semantics to the linked current fake; only observation, delays and failures live here.
    private sealed class RecordingCatalog : IUserScriptCatalog
    {
        internal FakeUserScriptCatalog Inner { get; } = new();
        internal List<UserScriptGlobalsEdit> Saves { get; } = [];
        internal UserScriptStoreFailure? NextSaveFailure { get; set; }
        internal UserScriptStoreFailure? NextReadFailure { get; set; }
        internal bool ThrowOnSave { get; set; }
        internal TaskCompletionSource? ReadGate { get; set; }
        internal TaskCompletionSource? SaveGate { get; set; }
        internal ImmutableArray<UserScriptInterpreter>? Interpreters { get; set; }
        internal int LibraryRemovals { get; private set; }
        internal int Approvals { get; private set; }
        internal int Reads { get; private set; }
        internal ImmutableHashSet<UserScriptIdentity>? LastSkipSet { get; private set; }

        public async ValueTask<UserScriptCatalogResult> ReadCatalogAsync(
            ImmutableHashSet<UserScriptIdentity> skippedGlobals, CancellationToken cancellationToken)
        {
            Reads++;
            LastSkipSet = skippedGlobals;
            if (ReadGate is { } gate)
            {
                await gate.Task.WaitAsync(cancellationToken);
            }
            if (NextReadFailure is { } failure)
            {
                NextReadFailure = null;
                return new UserScriptCatalogResult.Refused(failure);
            }
            return Project(await Inner.ReadCatalogAsync(skippedGlobals, cancellationToken));
        }

        public async ValueTask<UserScriptCatalogResult> SaveGlobalsAsync(UserScriptGlobalsEdit edit, CancellationToken cancellationToken)
        {
            Saves.Add(edit);
            if (SaveGate is { } gate)
            {
                await gate.Task.WaitAsync(cancellationToken);
            }
            if (ThrowOnSave)
            {
                ThrowOnSave = false;
                throw new IOException("Synthetic save failure.");
            }
            if (NextSaveFailure is { } failure)
            {
                NextSaveFailure = null;
                return new UserScriptCatalogResult.Refused(failure);
            }
            return Project(await Inner.SaveGlobalsAsync(edit, cancellationToken));
        }

        private UserScriptCatalogResult Project(UserScriptCatalogResult result)
        {
            return result is UserScriptCatalogResult.Ready ready && Interpreters is { } interpreters
                ? new UserScriptCatalogResult.Ready(ready.Snapshot with { Interpreters = interpreters })
                : result;
        }

        public ValueTask<UserScriptCatalogResult> RemoveAsync(UserScriptIdentity script, CancellationToken cancellationToken)
        {
            LibraryRemovals++;
            return Inner.RemoveAsync(script, cancellationToken);
        }

        public ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
        {
            return Inner.ImportAsync(name, sourcePath, cancellationToken);
        }

        public ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
        {
            return Inner.ReadAsync(identity, cancellationToken);
        }

        public ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken)
        {
            return Inner.ReadApprovalAsync(sha256, cancellationToken);
        }

        public ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken)
        {
            Approvals++;
            return Inner.SetApprovalAsync(sha256, approved, cancellationToken);
        }

        public ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken)
        {
            return Inner.IsApprovedAsync(sha256, cancellationToken);
        }

        public ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken)
        {
            Approvals++;
            return Inner.ApproveAsync(sha256, cancellationToken);
        }
    }
}
