// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Catalog probes reuse the existing process owner without executing a user script.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>The catalog factory binds both language probes to the host's existing runner and staging owner.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CatalogVersionBindingUsesExistingProcessOwner(bool standardError)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-version");
        ExternalProcessResult version = new(0, false, standardError ? string.Empty : "3.13", standardError ? "3.13" : string.Empty);
        ScriptRunner runner = new(versionResult: version);
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        SeedCatalogInterpreters(workspace);

        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal<UserScriptInterpreter>(
            [new(new UserScriptInterpreterId("python-main"), UserScriptLanguage.Python, "Python", "3.13"),
                new(new UserScriptInterpreterId("powershell-main"), UserScriptLanguage.PowerShell, "PowerShell", "3.13")],
            snapshot.Interpreters);
        Assert.Equal(2, runner.Commands.Count);
        Assert.Equal(workspace.PathFor("python3"), runner.Commands[0].ExecutablePath);
        Assert.Equal<string>(["--version"], runner.Commands[0].Arguments);
        Assert.Equal(workspace.PathFor("pwsh"), runner.Commands[1].ExecutablePath);
        Assert.Equal<string>(["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "$PSVersionTable.PSVersion.ToString()"],
            runner.Commands[1].Arguments);
        Assert.All(runner.Commands, command =>
        {
            Assert.Equal(TimeSpan.FromSeconds(StagedExternalProcessorHost.CatalogInterpreterProbeTimeoutSeconds), command.Timeout);
            Assert.NotNull(command.EnvironmentOverride);
            Assert.False(Directory.Exists(command.WorkingDirectory));
        });
        Assert.Null(snapshot.LastRun);
        Assert.Empty(snapshot.Entries);
    }

    /// <summary>Timeout, exit, cleanup and malformed version failures cannot produce a partial catalog.</summary>
    [Theory]
    [InlineData(-1, true, "3.13", ExternalProcessCleanup.Complete)]
    [InlineData(1, false, "3.13", ExternalProcessCleanup.Complete)]
    [InlineData(0, false, "3.13", ExternalProcessCleanup.TerminationUnconfirmed)]
    [InlineData(0, false, "3.13", ExternalProcessCleanup.OutputStreamHeldOpen)]
    [InlineData(0, false, "3.13", ExternalProcessCleanup.OutputReadFailed)]
    [InlineData(0, false, "", ExternalProcessCleanup.Complete)]
    [InlineData(0, false, "not-a-version", ExternalProcessCleanup.Complete)]
    [InlineData(0, false, "3.13 extra", ExternalProcessCleanup.Complete)]
    [InlineData(0, false, "3.13-", ExternalProcessCleanup.Complete)]
    [InlineData(0, false, "v7.5", ExternalProcessCleanup.Complete)]
    public async Task CatalogVersionFailureRemainsTyped(int exitCode, bool timedOut, string output,
        ExternalProcessCleanup cleanup)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-version");
        ExternalProcessResult version = new(exitCode, timedOut, output, string.Empty)
        {
            Cleanup = cleanup,
        };
        ScriptRunner runner = new(versionResult: version);
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        SeedCatalogInterpreters(workspace);

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(Assert.Single(runner.Commands).WorkingDirectory));
    }

    /// <summary>Preview and local-build interpreters stay selectable and keep the tag they print.</summary>
    [Theory]
    [InlineData("7.5.0-preview.3")]
    [InlineData("7.4.0-rc.1")]
    [InlineData("3.13.0rc1")]
    [InlineData("3.14.0a1")]
    [InlineData("3.12.0+")]
    public async Task PreviewCatalogVersionKeepsItsTag(string output)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-version");
        ScriptRunner runner = new(versionResult: new ExternalProcessResult(0, false, output, string.Empty));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        SeedCatalogInterpreters(workspace);

        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;

        Assert.All(snapshot.Interpreters, interpreter => Assert.Equal(output, interpreter.Version));
        Assert.Equal(2, snapshot.Interpreters.Length);
    }

    /// <summary>An oversized version observation cannot become a selectable interpreter.</summary>
    [Fact]
    public async Task OversizedCatalogVersionRemainsTyped()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-version");
        ScriptRunner runner = new(versionResult: new ExternalProcessResult(0, false, new string('1', 257), string.Empty));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        SeedCatalogInterpreters(workspace);

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(Assert.Single(runner.Commands).WorkingDirectory));
    }

    /// <summary>Existing runner start and capacity failures retain typed catalog failure and staging cleanup.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CatalogProbeStartFailureRemainsTyped(bool capacity)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-version");
        Exception failure = capacity ? new ExternalProcessCleanupCapacityException(1, 1)
            : new ExternalProcessStartFailedException(new IOException("Synthetic process start failure."));
        ScriptRunner runner = new(startFailure: failure);
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        SeedCatalogInterpreters(workspace);

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(Assert.Single(runner.Commands).WorkingDirectory));
    }

    /// <summary>Discovery with no saved path cannot start a process and reports unknown versions.</summary>
    [Fact]
    public async Task CatalogDiscoveryWithoutSavedPathsNeverStartsAProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-discovery");
        ScriptRunner runner = new(startFailure: new ExternalProcessStartFailedException(new IOException("No probe is allowed.")));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));

        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal<UserScriptInterpreter>(
            [new(new UserScriptInterpreterId("python-main"), UserScriptLanguage.Python, "Python", null),
                new(new UserScriptInterpreterId("powershell-main"), UserScriptLanguage.PowerShell, "PowerShell", null)],
            snapshot.Interpreters);
        Assert.Empty(runner.Commands);
        Assert.False(snapshot.RuleUsageComplete);
        Assert.Null(snapshot.LastRun);
    }

    /// <summary>Only the saved language path is probed, with version arguments and its separate five-second limit.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python)]
    [InlineData(UserScriptLanguage.PowerShell)]
    public async Task CatalogProbesOnlyTheSavedPathWithItsOwnTimeout(UserScriptLanguage language)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-configured");
        string savedPath = workspace.PathFor("configured interpreter");
        UserScriptInterpreterSettings settings = language == UserScriptLanguage.Python
            ? new(PythonPath: savedPath) : new(PowerShellPath: savedPath);
        ScriptCatalogFixture.SeedInterpreterSettings(workspace, settings);
        ScriptRunner runner = new(versionResult: new ExternalProcessResult(0, false, "3.13", string.Empty));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));

        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.Empty(runner.Commands);
        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;

        ExternalProcessStartInfo command = Assert.Single(runner.Commands);
        Assert.Equal(savedPath, command.ExecutablePath);
        string[] arguments = language == UserScriptLanguage.Python ? ["--version"]
            : ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "$PSVersionTable.PSVersion.ToString()"];
        Assert.Equal<string>(arguments, command.Arguments);
        Assert.Equal(TimeSpan.FromSeconds(5), command.Timeout);
        Assert.NotNull(command.EnvironmentOverride);
        Assert.False(Directory.Exists(command.WorkingDirectory));
        Assert.Equal("3.13", Assert.Single(snapshot.Interpreters, item => item.Language == language).Version);
        Assert.Null(Assert.Single(snapshot.Interpreters, item => item.Language != language).Version);
    }

    /// <summary>An unresolved saved Python path refuses the catalog as not found without trying platform Python discovery.</summary>
    [Fact]
    public async Task MissingSavedPathNeverFallsBackToDiscovery()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-missing");
        ScriptCatalogFixture.SeedInterpreterSettings(workspace, new(PythonPath: workspace.PathFor("missing-python")));
        ScriptRunner runner = new();
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false,
                name => Path.IsPathFullyQualified(name) ? null : workspace.PathFor(name)));

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        // Discovery would find "python" by name in the workspace; the refusal shows the saved path was not replaced.
        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.Empty(runner.Commands);
    }

    /// <summary>Saving interpreter paths uses only storage even when a resolved path would be probed during a catalog read.</summary>
    [Fact]
    public async Task CatalogSettingsSaveNeverStartsAProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-catalog-save");
        ScriptRunner runner = new(startFailure: new ExternalProcessStartFailedException(new IOException("No probe is allowed.")));
        StagedExternalProcessorHost host = CreateHost(workspace, runner);
        UserScriptCatalog catalog = host.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            NoCatalogRulesAsync, new UserScriptInterpreterResolver(false, workspace.PathFor));
        UserScriptInterpreterSettings settings = new(workspace.PathFor("python"), workspace.PathFor("powershell"));

        UserScriptInterpreterSettingsResult saved = await catalog.SaveInterpreterSettingsAsync(
            new(settings, 0), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(settings, 1), saved);
        Assert.Equal(saved, await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.Empty(runner.Commands);
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }

    private static void SeedCatalogInterpreters(TempWorkspace workspace)
    {
        ScriptCatalogFixture.SeedInterpreterSettings(workspace, new(workspace.PathFor("python3"), workspace.PathFor("pwsh")));
    }

    private static ValueTask<ImmutableArray<UserScriptRule>> NoCatalogRulesAsync(UserScriptIdentity script,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ImmutableArray<UserScriptRule>.Empty);
    }
}
