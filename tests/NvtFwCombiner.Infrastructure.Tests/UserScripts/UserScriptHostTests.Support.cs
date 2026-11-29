// Copyright (c) 2026. All rights reserved.

using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Shared fake process, approval and file support for user-script protocol tests.</summary>
public sealed partial class UserScriptHostTests
{
    private static readonly byte[] ScriptSource = Encoding.UTF8.GetBytes("# synthetic script\n");
    private static readonly byte[] InputSource = [1, 2, 3];

    internal static UserScriptRequest CreateRequest(
        IEnumerable<UserScriptRange>? writable = null,
        ReadOnlyMemory<byte>? script = null,
        UserScriptPhase phase = UserScriptPhase.Post,
        int timeout = UserScriptLimits.DefaultTimeoutSeconds,
        UserScriptLanguage language = UserScriptLanguage.Python)
    {
        ReadOnlyMemory<byte> source = script ?? ScriptSource;
        using JsonDocument parameters = JsonDocument.Parse("{\"value\":123}");
        return new("script-test", "SyntheticIC", new("synthetic-rule", "rule.json"), 0, phase,
            parameters.RootElement, new(language == UserScriptLanguage.Python ? "example.py" : "example.ps1", UserScriptProcessorAdapter.Hash(source.Span)),
            language, source, new byte[8],
            [new("visible", new("work", 0, 8), UserScriptRegionAccess.Write),
                new("hidden", new("work", 0, 1), UserScriptRegionAccess.Hidden)],
            [new("version", new("work", 0, 1), null)],
            [new UserScriptInput("dp", InputSource)],
            writable ?? [new UserScriptRange("work", 0, 8)], timeout);
    }

    private static StagedExternalProcessorHost CreateHost(
        TempWorkspace workspace,
        ScriptRunner runner,
        ApprovalStore? approvals = null,
        Func<string, string?>? findExecutable = null)
    {
        return new(Path.Combine(workspace.Root, "staging"), runner,
            new UserScriptProcessorAdapter(approvals ?? new ApprovalStore(true), new(),
                new(false, findExecutable ?? (_ => Path.Combine(workspace.Root, "interpreter"))), new ManualTimeProvider()));
    }

    private static async ValueTask WriteBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async ValueTask<byte[]> ReadBytesAsync(string path, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
        using MemoryStream buffer = new();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static ValueTask WriteResultAsync(string directory, string json, CancellationToken cancellationToken)
    {
        return WriteBytesAsync(Path.Combine(directory, "result.json"), Encoding.UTF8.GetBytes(json), cancellationToken);
    }

    private sealed class ApprovalStore(bool approved) : IUserScriptApprovalStore
    {
        // Mutated only by the owning test's sequential arrange/act flow.
        private readonly HashSet<string> _approvedHashes = new(StringComparer.Ordinal);
        private bool _approveAll = approved;

        public ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(_approveAll || _approvedHashes.Contains(sha256));
        }

        public ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _approveAll = false;
            _ = _approvedHashes.Add(sha256);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptRunner(
        Func<ExternalProcessStartInfo, CancellationToken, ValueTask>? action = null,
        ExternalProcessResult? result = null,
        Exception? startFailure = null,
        ExternalProcessResult? versionResult = null) : IExternalProcessRunner
    {
        // The host invokes this runner sequentially; each test owns one instance.
        internal List<ExternalProcessStartInfo> Commands { get; } = [];

        public async ValueTask<ExternalProcessResult> RunAsync(ExternalProcessStartInfo startInfo, CancellationToken cancellationToken)
        {
            Commands.Add(startInfo);
            if (startFailure is not null)
            {
                throw startFailure;
            }

            if (startInfo.Arguments.Contains("--version", StringComparer.Ordinal) ||
                startInfo.Arguments.Contains("-Command", StringComparer.Ordinal))
            {
                return versionResult ?? new(0, false, "Synthetic interpreter 3.0", string.Empty);
            }

            if (action is not null)
            {
                await action(startInfo, cancellationToken);
            }

            return result ?? new(0, false, string.Empty, string.Empty);
        }
    }

    internal static void CreateSymbolicLinkOrSkip(Action createLink)
    {
        try
        {
            createLink();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("Symbolic link creation requires platform support/permission; the activation link gate remains unverified.");
        }
    }
}
