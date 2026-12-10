// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Captures dormant catalog settings and projects them through the existing rule-run owners.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Later settings writes affect later captures, while an earlier run retains order, language, timeout and paths.</summary>
    [Fact]
    public async Task CapturedSettingsRemainStableAcrossCatalogWrites()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new(versionResult: new ExternalProcessResult(0, false, "3.13", string.Empty));
        RuleFixture seed = await RuleAsync(workspace, runner, localScripts: false);
        UserScriptCatalog catalog = ExecutionCatalog(workspace, runner);
        UserScriptIdentity powershell = await ImportRuleScriptAsync(workspace,
            new UserScriptLibrary(workspace.PathFor("user"), seed.Clock), "global.ps1");
        UserScriptCatalogSnapshot before = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.SaveGlobalsAsync(
            new([new(powershell, TimeSpan.FromSeconds(13), new UserScriptInterpreterId("powershell-main")),
                new(seed.Global, TimeSpan.FromSeconds(17), new UserScriptInterpreterId("python-main"))], before.Revision),
            TestContext.Current.CancellationToken)).Snapshot;
        UserScriptInterpreterSettings original = new(workspace.PathFor("python-old"), workspace.PathFor("pwsh-old"));
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await catalog.SaveInterpreterSettingsAsync(
            new(original, saved.Revision), TestContext.Current.CancellationToken));
        runner.Commands.Clear();

        (UserScriptExecutionSettings? captured, UserScriptStoreFailure? failure) = await catalog.ReadExecutionSettingsAsync(
            [], TestContext.Current.CancellationToken);
        UserScriptExecutionSettings first = Assert.IsType<UserScriptExecutionSettings>(captured);
        Assert.Null(failure);
        Assert.Empty(runner.Commands);
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.SaveGlobalsAsync(
            new([new(seed.Global)], first.Revision), TestContext.Current.CancellationToken));
        UserScriptInterpreterSettingsResult.Ready current = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        UserScriptInterpreterSettings replacement = new(workspace.PathFor("python-new"), workspace.PathFor("pwsh-new"));
        UserScriptInterpreterSettingsResult.Ready changed = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.SaveInterpreterSettingsAsync(new(replacement, current.Revision), TestContext.Current.CancellationToken));
        (UserScriptExecutionSettings? later, UserScriptStoreFailure? laterFailure) = await catalog.ReadExecutionSettingsAsync(
            [], TestContext.Current.CancellationToken);
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, scriptSettings: first);
        using RuleRunService service = fixture.CreateService();
        runner.Commands.Clear();
        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(
            fixture.Request with { AllowedScriptHashes = fixture.Request.AllowedScriptHashes.Add(powershell.Sha256) },
            TestContext.Current.CancellationToken));

        Assert.Equal(original, first.Interpreters);
        Assert.Equal([powershell, seed.Global], first.Globals.Select(static step => step.Script));
        Assert.Equal([UserScriptLanguage.PowerShell, UserScriptLanguage.Python], first.Globals.Select(static step => step.Language));
        Assert.Equal([13, 17], first.Globals.Select(static step => step.TimeoutSeconds));
        Assert.Equal([original.PowerShellPath, original.PowerShellPath, original.PythonPath, original.PythonPath],
            runner.Commands.Select(static command => command.ExecutablePath));
        Assert.Equal([13d, 13d, 17d, 17d], runner.Commands.Select(static command => command.Timeout.TotalSeconds));
        Assert.Null(laterFailure);
        UserScriptExecutionSettings second = Assert.IsType<UserScriptExecutionSettings>(later);
        Assert.Equal(replacement, second.Interpreters);
        Assert.Equal(changed.Revision, second.Revision);
        Assert.Equal(seed.Global, Assert.Single(second.Globals).Script);
        Assert.Equal(UserScriptLimits.DefaultTimeoutSeconds, second.Globals[0].TimeoutSeconds);
        Assert.Equal([1, .. new byte[31]], await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
    }

    /// <summary>An explicit interpreter disappearing after capture is refused without discovering another executable.</summary>
    [Fact]
    public async Task CapturedMissingInterpreterIsRefusedWithoutFallback()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture seed = await RuleAsync(workspace, runner, localScripts: false);
        UserScriptCatalog catalog = ExecutionCatalog(workspace, runner);
        UserScriptCatalogSnapshot before = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.SaveGlobalsAsync(
            new([new(seed.Global)], before.Revision), TestContext.Current.CancellationToken)).Snapshot;
        string missing = workspace.PathFor("missing-python");
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await catalog.SaveInterpreterSettingsAsync(
            new(new(missing), saved.Revision), TestContext.Current.CancellationToken));
        (UserScriptExecutionSettings? captured, UserScriptStoreFailure? failure) = await catalog.ReadExecutionSettingsAsync(
            [], TestContext.Current.CancellationToken);
        List<string> lookups = [];
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false,
            scriptSettings: Assert.IsType<UserScriptExecutionSettings>(captured), findExecutable: name =>
            {
                lookups.Add(name);
                return name == missing ? null : workspace.PathFor("fallback");
            });
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Failed result = Assert.IsType<RuleRunResult.Failed>(await service.RunAsync(fixture.Request,
            TestContext.Current.CancellationToken));

        Assert.Null(failure);
        Assert.Equal([missing], lookups);
        Assert.Empty(runner.Commands);
        Assert.Equal(UserScriptFailureReason.MissingInterpreter,
            Assert.Single(Assert.IsType<RuleRunScriptAudit>(result.UserScripts).Steps).FailureReason);
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
    }

    /// <summary>Exact Skip avoids reading corrupt source; a different hash cannot hide the corruption.</summary>
    [Fact]
    public async Task ExecutionCaptureDoesNotReadExactSkippedSource()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        RuleFixture seed = await RuleAsync(workspace, runner, localScripts: false);
        UserScriptCatalog catalog = ExecutionCatalog(workspace, runner);
        UserScriptCatalogSnapshot before = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await catalog.SaveGlobalsAsync(
            new([new(seed.Skipped)], before.Revision), TestContext.Current.CancellationToken));
        (UserScriptExecutionSettings? initial, _) = await catalog.ReadExecutionSettingsAsync(
            [seed.Skipped], TestContext.Current.CancellationToken);
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false,
            scriptSettings: Assert.IsType<UserScriptExecutionSettings>(initial));
        _ = workspace.Write(Path.Combine("user", "scripts", seed.Skipped.Name, seed.Skipped.Sha256), [0xFF]);

        (UserScriptExecutionSettings? captured, UserScriptStoreFailure? failure) = await catalog.ReadExecutionSettingsAsync(
            [seed.Skipped], TestContext.Current.CancellationToken);
        (UserScriptExecutionSettings? refused, UserScriptStoreFailure? reason) = await catalog.ReadExecutionSettingsAsync(
            [new UserScriptIdentity(seed.Skipped.Name, new string('a', 64))], TestContext.Current.CancellationToken);
        using RuleRunService service = fixture.CreateService();
        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request,
            TestContext.Current.CancellationToken));

        Assert.Null(failure);
        Assert.Equal(seed.Skipped, Assert.Single(Assert.IsType<UserScriptExecutionSettings>(captured).Globals).Script);
        Assert.Null(refused);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, reason);
        Assert.Equal([1, .. new byte[31]], await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Empty(runner.Commands);
    }

    /// <summary>An empty captured global list preserves the complete existing no-script output.</summary>
    [Fact]
    public async Task EmptyExecutionSnapshotKeepsExistingBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ScriptRunner runner = new();
        UserScriptCatalog catalog = ExecutionCatalog(workspace, runner);
        (UserScriptExecutionSettings? captured, UserScriptStoreFailure? failure) = await catalog.ReadExecutionSettingsAsync(
            [], TestContext.Current.CancellationToken);
        RuleFixture fixture = await RuleAsync(workspace, runner, localScripts: false, globalScripts: false,
            scriptSettings: Assert.IsType<UserScriptExecutionSettings>(captured));
        using RuleRunService service = fixture.CreateService();

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(fixture.Request,
            TestContext.Current.CancellationToken));

        Assert.Null(failure);
        Assert.Equal([1, .. new byte[31]], await ReadBytesAsync(result.Receipt.OutputId, TestContext.Current.CancellationToken));
        Assert.Null(result.Report.UserScripts);
        Assert.Empty(runner.Commands);
    }

    private static UserScriptCatalog ExecutionCatalog(TempWorkspace workspace, ScriptRunner runner)
    {
        return CreateHost(workspace, runner).CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            static (_, _) => ValueTask.FromResult(ImmutableArray<UserScriptRule>.Empty),
            new UserScriptInterpreterResolver(false, workspace.PathFor));
    }
}
