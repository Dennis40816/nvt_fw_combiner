// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises dormant script settings through the production host with isolated local state.</summary>
public sealed class UserScriptSettingsBootstrapTests
{
    /// <summary>Both ports share one formal adapter and persist beneath the caller's local-state directory.</summary>
    [Fact]
    public async Task HostSharesOnePersistentCatalogInTheSuppliedDirectory()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-settings-host");
        string localStateDirectory = workspace.PathFor("local-state");

        CompositionHostServices host = CompositionHostServices.Create(localStateDirectory);

        Assert.False(Directory.Exists(localStateDirectory));
        _ = Assert.IsType<UserScriptCatalog>(host.UserScriptCatalog);
        Assert.Same(host.UserScriptCatalog, host.UserScriptInterpreterSettings);
        UserScriptInterpreterSettingsResult.Ready before = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await host.UserScriptInterpreterSettings.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        UserScriptInterpreterSettings settings = new(workspace.PathFor("python"), workspace.PathFor("powershell"));

        UserScriptInterpreterSettingsResult saved = await host.UserScriptInterpreterSettings.SaveInterpreterSettingsAsync(
            new(settings, before.Revision), TestContext.Current.CancellationToken);
        CompositionHostServices reopened = CompositionHostServices.Create(localStateDirectory);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(settings, 1), saved);
        Assert.Equal(saved, await reopened.UserScriptInterpreterSettings.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.True(File.Exists(Path.Combine(localStateDirectory, "user-scripts", "script-interpreters.json")));
        Assert.True(File.Exists(Path.Combine(localStateDirectory, "user-scripts", "script-revision.json")));
        Assert.False(Directory.Exists(Path.Combine(localStateDirectory, "user-scripts", "staging")));
    }

    /// <summary>The production known-rule reader is empty, explicitly incomplete, and has no run history.</summary>
    [Fact]
    public async Task HostCatalogKeepsRuleUsageIncompleteAndExecutionDormant()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-catalog-host");
        string localStateDirectory = workspace.PathFor("local-state");
        CompositionHostServices host = CompositionHostServices.Create(localStateDirectory);
        string source = workspace.Write("example.py", [35, 32, 10]);
        UserScriptLibraryResult imported = await host.UserScriptCatalog.ImportAsync(
            "example.py", source, TestContext.Current.CancellationToken);
        Assert.Null(imported.Failure);
        UserScriptIdentity script = Assert.IsType<UserScriptIdentity>(imported.Identity);

        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;

        UserScriptCatalogEntry entry = Assert.Single(snapshot.Entries);
        Assert.Equal(script, entry.Script);
        Assert.Equal(UserScriptLanguage.Python, entry.Language);
        Assert.False(entry.Approved);
        Assert.Empty(entry.UsedByRules);
        Assert.Empty(snapshot.Globals);
        Assert.Empty(snapshot.SkippedGlobals);
        Assert.Null(snapshot.LastRun);
        Assert.False(snapshot.RuleUsageComplete);
        Assert.All(snapshot.Interpreters, interpreter => Assert.Null(interpreter.Version));
        Assert.False(Directory.Exists(Path.Combine(localStateDirectory, "user-scripts", "staging")));
    }
}
