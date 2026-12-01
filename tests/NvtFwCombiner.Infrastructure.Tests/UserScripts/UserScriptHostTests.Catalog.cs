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
            Assert.Equal(TimeSpan.FromSeconds(UserScriptLimits.DefaultTimeoutSeconds), command.Timeout);
            _ = Assert.NotNull(command.EnvironmentOverride);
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

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(Assert.Single(runner.Commands).WorkingDirectory));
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

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(Assert.Single(runner.Commands).WorkingDirectory));
    }

    private static ValueTask<ImmutableArray<UserScriptRule>> NoCatalogRulesAsync(UserScriptIdentity script,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ImmutableArray<UserScriptRule>.Empty);
    }
}
