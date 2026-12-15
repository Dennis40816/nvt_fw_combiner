// Copyright (c) 2026. All rights reserved.

using Nvt.Core.Processes;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Deterministic mutation attempts at the interpreter launch boundary.</summary>
public sealed partial class UserScriptHostTests
{
    /// <summary>Without Windows custody, every script placement refuses before probe, execution or output adoption.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Pre, false)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Post, false)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Global, false)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Pre, false)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Post, false)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Global, false)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Pre, true)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Post, true)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Global, true)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Pre, true)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Post, true)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Global, true)]
    public async Task NonWindowsCustodyRefusesBeforeAnyProcess(
        UserScriptLanguage language, UserScriptPhase phase, bool configured)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-custody");
        ScriptRunner runner = new();
        string interpreterPath = workspace.PathFor("interpreter");
        UserScriptInterpreterSettings settings = configured ? new(interpreterPath, interpreterPath) : new();
        UserScriptRunner host = new(workspace.PathFor("staging"), _ => runner,
            new UserScriptProcessorAdapter(settings, new(false, _ => interpreterPath), TimeProvider.System));

        UserScriptOutcome outcome = await host.RunUserScriptAsync(
            CreateRequest(language: language, phase: phase), TestContext.Current.CancellationToken);

        Assert.Empty(runner.Commands);
        Assert.Equal(UserScriptOutcomeKind.Unusable, outcome.Kind);
        Assert.Equal(UserScriptFailureReason.StagingUnavailable, outcome.FailureReason);
        Assert.True(outcome.OutputBytes.IsEmpty);
        Assert.Null(outcome.Execution);
        Assert.Null(outcome.Mutation);
        Assert.False(Directory.Exists(workspace.PathFor("staging")));
    }

    /// <summary>Detached artifact custody retains cleanup ownership and permits the same run id after release.</summary>
    [Fact]
    public async Task DetachedCancellationCleansStagingAfterArtifactRelease()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-detached");
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        StagedArtifactFileLease? detached = null;
        ScriptRunner? runner = null;
        runner = new ScriptRunner(async (_, token) =>
        {
            detached = runner!.Artifacts?.Transfer();
            Assert.NotNull(detached);
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
        });
        UserScriptRunner host = CreateHost(workspace, runner);
        string runDirectory = Path.Combine(workspace.Root, "staging", "script-test");
        try
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await host.RunUserScriptAsync(CreateRequest(), cancellation.Token));
            Assert.True(Directory.Exists(runDirectory));
        }
        finally
        {
            detached?.Dispose();
        }

        Assert.False(Directory.Exists(runDirectory));
        UserScriptOutcome retry = await CreateHost(workspace, new ScriptRunner()).RunUserScriptAsync(
            CreateRequest(), TestContext.Current.CancellationToken);
        Assert.Equal(UserScriptOutcomeKind.Usable, retry.Kind);
        Assert.Equal(new byte[8], retry.OutputBytes.ToArray());
        Assert.False(Directory.Exists(runDirectory));
    }

    /// <summary>The interpreter can read only the admitted artifact after overwrite and replacement attempts.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python, "script/example.py")]
    [InlineData(UserScriptLanguage.PowerShell, "script/example.ps1")]
    [InlineData(UserScriptLanguage.Python, "script/nfc_script.py")]
    [InlineData(UserScriptLanguage.Python, "request.json")]
    public async Task LaunchKeepsImmutableArtifactProtected(UserScriptLanguage language, string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-launch");
        string replacement = workspace.Write("replacement.bin", [99]);
        ScriptRunner runner = new(async (command, token) =>
        {
            string path = Path.Combine(command.WorkingDirectory, relativePath);
            byte[] admitted = await ReadBytesAsync(path, token);
            Exception? overwrite = await Record.ExceptionAsync(async () =>
                await WriteBytesAsync(path, new ReadOnlyMemory<byte>([98]), token));
            Exception? replace = Record.Exception(() => File.Move(replacement, path, overwrite: true));

            // This is the runner boundary: emulate the interpreter's path read after both attacks.
            Assert.Equal(admitted, await ReadBytesAsync(path, token));
            _ = Assert.IsType<IOException>(overwrite, exactMatch: false);
            _ = Assert.IsType<UnauthorizedAccessException>(replace);
            _ = Assert.Throws<IOException>(() => Directory.Move(
                Path.GetDirectoryName(path) ?? throw new InvalidOperationException("Missing artifact directory."),
                Path.Combine(workspace.Root, "moved-artifacts")));
        });
        UserScriptRunner host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(CreateRequest(language: language), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(new byte[8], outcome.OutputBytes.ToArray());
        Assert.False(Directory.Exists(Path.Combine(workspace.Root, "staging", "script-test")));
    }

    /// <summary>Every terminal path releases script custody before owned staging cleanup.</summary>
    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("cancel")]
    [InlineData("start-failure")]
    public async Task LaunchReleasesProtectionOnEveryTerminalPath(string terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-launch");
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource finish = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptRunner runner = new(async (command, token) =>
        {
            string path = Path.Combine(command.WorkingDirectory, "script", "example.py");
            _ = Assert.Throws<IOException>(() =>
            {
                using FileStream writer = new(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            });
            entered.SetResult();
            await finish.Task.WaitAsync(token);
            if (terminal == "start-failure")
            {
                throw new ExternalProcessStartFailedException(new System.ComponentModel.Win32Exception(5));
            }
        }, result: new(terminal == "failure" ? 7 : 0, false, string.Empty, string.Empty));
        UserScriptRunner host = CreateHost(workspace, runner);
        Task<UserScriptOutcome> execution = host.RunUserScriptAsync(CreateRequest(), cancellation.Token).AsTask();
        Task first = await Task.WhenAny(entered.Task, execution);
        Assert.Same(entered.Task, first);

        if (terminal == "cancel")
        {
            await cancellation.CancelAsync();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        }
        else
        {
            finish.SetResult();
            UserScriptOutcome outcome = await execution;
            Assert.Equal(terminal == "success" ? UserScriptOutcomeKind.Usable : UserScriptOutcomeKind.Unusable, outcome.Kind);
        }

        string runDirectory = Path.Combine(workspace.Root, "staging", "script-test");
        Assert.False(Directory.Exists(runDirectory));
        string released = workspace.Write("staging/script-test/script/example.py", ScriptSource);
        await WriteBytesAsync(released, new ReadOnlyMemory<byte>([97]), TestContext.Current.CancellationToken);
        File.Move(released, Path.Combine(workspace.Root, "released.py"));
    }
}
