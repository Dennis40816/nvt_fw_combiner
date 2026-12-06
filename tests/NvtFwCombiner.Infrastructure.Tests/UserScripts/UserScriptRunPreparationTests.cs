// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>The existing catalog adapter supplies one revision and never invokes a user-script host.</summary>
public sealed class UserScriptRunPreparationTests
{
    /// <summary>Every kind of settings/library write invalidates consent based on an earlier preparation.</summary>
    [Theory]
    [InlineData("globals")]
    [InlineData("interpreters")]
    [InlineData("library")]
    public async Task ChangedSettingsRevisionRefusesPreparedRun(string mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        UserScriptRunPreparationResult.ConfirmationRequired initial = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            await fixture.Catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken));
        _ = await MutateAsync(fixture, before, mutation);

        UserScriptRunPreparationResult result = await fixture.CreateCatalog().PrepareRunAsync(
            new(initial.Preparation.Revision, before.Globals.Select(static global => global.Script.Sha256)), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
    }

    /// <summary>Preparing preserves stored order and timeout and does not persist consent.</summary>
    [Fact]
    public async Task PreparationReusesOrderedSettingsWithoutSavingConsent()
    {
        using ScriptCatalogFixture fixture = new();
        _ = await fixture.SeedAsync(1);
        UserScriptIdentity powershell = await fixture.ImportAsync("script.ps1");
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([new(powershell, TimeSpan.FromSeconds(17), before.Interpreters[1].Id), before.Globals[0]], before.Revision),
            TestContext.Current.CancellationToken)).Snapshot;

        UserScriptRunPreparationResult.Ready ready = Assert.IsType<UserScriptRunPreparationResult.Ready>(await fixture.Catalog.PrepareRunAsync(
            new(saved.Revision, saved.Globals.Select(static global => global.Script.Sha256)), TestContext.Current.CancellationToken));
        UserScriptRunPreparationResult.ConfirmationRequired next = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            await fixture.CreateCatalog().PrepareRunAsync(new(), TestContext.Current.CancellationToken));

        Assert.Equal(saved.Revision, ready.Preparation.Revision);
        Assert.Equal(saved.Globals.Select(static global => global.Script), ready.Preparation.Globals.Select(static step => step.Script));
        Assert.Equal(17, ready.Preparation.Globals[0].TimeoutSeconds);
        Assert.Equal(UserScriptLanguage.PowerShell, ready.Preparation.Globals[0].Language);
        Assert.Equal(2, next.Confirmation.Confirmations.Length);
        Assert.Equal(saved.Revision, (await fixture.ReadAsync()).Revision);
    }

    /// <summary>Default discovery starts no probe; a configured interpreter retains the catalog's version-only probe.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreparationUsesOnlyTheExistingVersionProbe(bool configured)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(configured ? fixture.Workspace.PathFor("python3") : null, null), before.Revision), TestContext.Current.CancellationToken));
        List<ResolvedUserScriptInterpreter> probes = [];
        UserScriptCatalogSeams seams = new(TimeProvider.System,
            static (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]), (interpreter, _) =>
            {
                probes.Add(interpreter);
                return ValueTask.FromResult<string?>("Python 3.13");
            });
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, fixture.Workspace.PathFor));

        UserScriptRunPreparationResult.ConfirmationRequired result = Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(
            await catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken));

        Assert.Equal(configured ? 1 : 0, probes.Count);
        Assert.Equal(configured ? "3.13" : null, result.Preparation.Interpreters[0].Version);
    }

    /// <summary>Invalid stored globals remain a typed catalog refusal without a partial preparation.</summary>
    [Fact]
    public async Task CatalogFailureIsPreserved()
    {
        using ScriptCatalogFixture fixture = new();
        _ = await fixture.SeedAsync(1);
        _ = fixture.Workspace.Write("user/script-globals.json", "{}"u8.ToArray());

        UserScriptRunPreparationResult result = await fixture.Catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidGlobals, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
    }

    /// <summary>A cancelled catalog read remains a typed refusal and cannot publish a preparation.</summary>
    [Fact]
    public async Task CancelledPreparationPreservesCatalogFailure()
    {
        using ScriptCatalogFixture fixture = new();

        UserScriptRunPreparationResult result = await fixture.Catalog.PrepareRunAsync(new(), new CancellationToken(true));

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
    }

    /// <summary>No globals means unrelated broken interpreters cannot prevent an ordinary composition run.</summary>
    [Fact]
    public async Task EmptyGlobalsDoNotProbeConfiguredInterpreters()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace,
            new UserScriptInterpreterSettings(PythonPath: fixture.Workspace.PathFor("python3")));
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"),
            new UserScriptCatalogSeams(TimeProvider.System,
                static (_, _) => throw new InvalidOperationException("No library inventory is needed."),
                static (_, _) => throw new InvalidOperationException("No interpreter probe is allowed.")),
            new UserScriptInterpreterResolver(false, fixture.Workspace.PathFor));

        UserScriptRunPreparationResult.Ready result = Assert.IsType<UserScriptRunPreparationResult.Ready>(
            await catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken));

        Assert.Empty(result.Preparation.Globals);
        Assert.Empty(result.Preparation.Interpreters);
    }

    /// <summary>An empty list needs neither a revision ledger nor writable lock custody.</summary>
    [Fact]
    public async Task EmptyGlobalsIgnoreDamagedRevision()
    {
        using ScriptCatalogFixture fixture = new();
        _ = fixture.Workspace.Write("user/script-globals.json", "{\"schemaVersion\":1,\"entries\":[]}"u8.ToArray());
        _ = fixture.Workspace.Write("user/script-revision.json", "{}"u8.ToArray());

        UserScriptRunPreparationResult.Ready result = Assert.IsType<UserScriptRunPreparationResult.Ready>(
            await fixture.Catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken));

        Assert.Empty(result.Preparation.Globals);
        Assert.Empty(result.Preparation.Interpreters);
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/.user-scripts.lock")));
    }

    /// <summary>An unreadable global-list document cannot be assumed empty.</summary>
    [Fact]
    public async Task UnreadableGlobalsStillRefusePreparation()
    {
        using ScriptCatalogFixture fixture = new();
        string globals = fixture.Workspace.Write("user/script-globals.json", "{\"schemaVersion\":1,\"entries\":[]}"u8.ToArray());
        using FileStream custody = new(globals, FileMode.Open, FileAccess.Read, FileShare.None);

        UserScriptRunPreparationResult.Refused result = Assert.IsType<UserScriptRunPreparationResult.Refused>(
            await fixture.Catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.Unavailable, result.Failure);
    }

    private static async Task<object> MutateAsync(ScriptCatalogFixture fixture, UserScriptCatalogSnapshot before, string mutation)
    {
        return mutation switch
        {
            "globals" => Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
                new([], before.Revision), TestContext.Current.CancellationToken)),
            "interpreters" => Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await fixture.Catalog.SaveInterpreterSettingsAsync(
                new(new(), before.Revision), TestContext.Current.CancellationToken)),
            "library" => await fixture.ImportAsync("another.py"),
            _ => throw new ArgumentOutOfRangeException(nameof(mutation)),
        };
    }
}
