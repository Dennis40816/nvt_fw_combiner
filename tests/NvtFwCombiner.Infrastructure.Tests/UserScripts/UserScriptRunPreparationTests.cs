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

    /// <summary>A configured interpreter that no longer exists refuses a run only while a global script needs one.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task MissingConfiguredInterpreterRefusesOnlyWithGlobals(int globals)
    {
        using ScriptCatalogFixture fixture = new();
        _ = await fixture.SeedAsync(globals);
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new(fixture.Workspace.PathFor("python3"), null));
        UserScriptCatalogSeams seams = new(TimeProvider.System,
            static (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]),
            static (_, _) => ValueTask.FromResult<string?>(null));
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, static _ => null));

        UserScriptRunPreparationResult result = await catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken);

        if (globals == 0)
        {
            Assert.Empty(Assert.IsType<UserScriptRunPreparationResult.Ready>(result).Preparation.Globals);
        }
        else
        {
            Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
        }
        _ = Assert.IsType<UserScriptCatalogResult.Refused>(await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken));
    }

    /// <summary>A configured interpreter that fails its version check blocks only a run that needs it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BrokenConfiguredInterpreterRefusesOnlyWhenAScriptNeedsIt(bool needsPython)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(needsPython ? 1 : 0);
        if (!needsPython)
        {
            UserScriptIdentity powershell = await fixture.ImportAsync("script.ps1");
            before = await fixture.ReadAsync();
            _ = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
                new([new(powershell)], before.Revision), TestContext.Current.CancellationToken));
        }

        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new(fixture.Workspace.PathFor("python3"), null));
        UserScriptCatalogSeams seams = new(TimeProvider.System,
            static (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]),
            static (_, _) => ValueTask.FromResult<string?>(null));
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, fixture.Workspace.PathFor));

        UserScriptRunPreparationResult result = await catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken);

        if (needsPython)
        {
            Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptRunPreparationResult.Refused>(result).Failure);
        }
        else
        {
            _ = Assert.Single(Assert.IsType<UserScriptRunPreparationResult.ConfirmationRequired>(result).Preparation.Globals);
        }

        _ = Assert.IsType<UserScriptCatalogResult.Refused>(await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken));
    }

    /// <summary>A skipped pinned global needs neither its stale configured interpreter nor consent.</summary>
    [Fact]
    public async Task SkippedGlobalAllowsMissingConfiguredInterpreter()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        UserScriptGlobalEntry pinned = before.Globals[0] with { Interpreter = before.Interpreters[0].Id };
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([pinned], before.Revision), TestContext.Current.CancellationToken));
        string missing = fixture.Workspace.PathFor("removed-python");
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new(missing, null));
        UserScriptCatalogSeams seams = new(TimeProvider.System,
            static (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]),
            static (_, _) => throw new InvalidOperationException("A missing interpreter cannot be probed."));
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, name => name == missing ? null : fixture.Workspace.PathFor(name)));

        UserScriptRunPreparationResult result = await catalog.PrepareRunAsync(
            new(skippedScripts: [pinned.Script]), TestContext.Current.CancellationToken);

        UserScriptRunPreparation preparation = Assert.IsType<UserScriptRunPreparationResult.Ready>(result).Preparation;
        Assert.Equal(pinned.Script, Assert.Single(preparation.Globals).Script);
        Assert.DoesNotContain(preparation.Interpreters, static interpreter => interpreter.Language == UserScriptLanguage.Python);
        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound,
            Assert.IsType<UserScriptCatalogResult.Refused>(await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Failure);
    }

    /// <summary>A Python global can run while the configured PowerShell interpreter is missing.</summary>
    [Fact]
    public async Task MissingOtherLanguageInterpreterDoesNotBlockGlobal()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        string missing = fixture.Workspace.PathFor("removed-pwsh");
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new(null, missing));
        UserScriptCatalogSeams seams = new(TimeProvider.System,
            static (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]),
            static (_, _) => throw new InvalidOperationException("An unconfigured interpreter needs no probe."));
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, name => name == missing ? null : fixture.Workspace.PathFor(name)));

        UserScriptRunPreparationResult result = await catalog.PrepareRunAsync(
            new(allowedScriptHashes: [before.Globals[0].Script.Sha256]), TestContext.Current.CancellationToken);

        UserScriptRunPreparation preparation = Assert.IsType<UserScriptRunPreparationResult.Ready>(result).Preparation;
        Assert.Equal(before.Globals[0].Script, Assert.Single(preparation.Globals).Script);
        Assert.Equal(UserScriptLanguage.Python, Assert.Single(preparation.Interpreters).Language);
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
