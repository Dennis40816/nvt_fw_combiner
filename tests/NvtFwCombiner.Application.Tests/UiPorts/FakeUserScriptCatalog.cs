// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using ExternalProcessInvocation = NvtFwCombiner.Application.Composition.ExternalProcessInvocation;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable C4 fake with verified synthetic sources, exact-hash consent and immutable audit data.</summary>
public sealed class FakeUserScriptCatalog : IUserScriptCatalog
{
    private readonly UserScriptStoreFailure? _refusal;
    private readonly Task<RuleRunScriptAudit?> _lastRun;
    // UI-thread-only fixture state; public results always own their collections and bytes.
    private ImmutableArray<UserScriptCatalogEntry> _entries;
    private ImmutableDictionary<UserScriptIdentity, ImmutableArray<byte>> _sources;
    private ImmutableHashSet<string> _approved;
    private GlobalSettings _settings;
    private readonly ImmutableArray<UserScriptInterpreter> _interpreters =
    [
        new(new UserScriptInterpreterId("python-main"), UserScriptLanguage.Python, "Python", "3.13"),
        new(new UserScriptInterpreterId("powershell-main"), UserScriptLanguage.PowerShell, "PowerShell", "7.5"),
    ];

    private sealed record GlobalSettings(ImmutableArray<UserScriptGlobalEntry> Entries, long Revision);

    /// <summary>Creates normal, empty or 500-row data, or a deterministic typed storage refusal.</summary>
    public FakeUserScriptCatalog(UiPortSample sample = UiPortSample.Normal, UserScriptStoreFailure? refusal = null)
    {
        _refusal = refusal;
        _sources = Enumerable.Range(0, UiPortSamples.Count(sample)).ToImmutableDictionary(
            static index => Identity("script-" + UiPortSamples.Id(index) + ".py", Source(index)),
            Source);
        _entries = [.. _sources.Keys.OrderBy(static script => script.Name, StringComparer.Ordinal)
            .Select(static (script, index) => new UserScriptCatalogEntry(script, UserScriptLanguage.Python, false,
                index == 0 ? [new UserScriptRule("user-demo", "rule.yaml")] : []))];
        _approved = _entries.Length > 1 ? ImmutableHashSet.Create(StringComparer.Ordinal, _entries[1].Script.Sha256)
            : ImmutableHashSet.Create<string>(StringComparer.Ordinal);
        _lastRun = _entries.IsEmpty ? Task.FromResult<RuleRunScriptAudit?>(null) : CreateLastRunAsync(Step(_entries[0]));
        _settings = new([.. _entries.Select(static entry => new UserScriptGlobalEntry(entry.Script))], 0);
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptCatalogResult> ReadCatalogAsync(ImmutableHashSet<UserScriptIdentity> skippedGlobals,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skippedGlobals);
        if (cancellationToken.IsCancellationRequested)
        {
            return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.Unavailable);
        }
        if (_refusal is { } failure)
        {
            return new UserScriptCatalogResult.Refused(failure);
        }

        RuleRunScriptAudit? lastRun = await _lastRun.ConfigureAwait(false);
        return new UserScriptCatalogResult.Ready(
            new UserScriptCatalogSnapshot([.. _entries.Select(entry => entry with { Approved = _approved.Contains(entry.Script.Sha256) })],
                _settings.Entries, skippedGlobals, lastRun, _settings.Revision, _interpreters));
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptCatalogResult> SaveGlobalsAsync(UserScriptGlobalsEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        _ = await _lastRun.ConfigureAwait(false);
        UserScriptStoreFailure? failure = WriteFailure(cancellationToken);
        if (failure is not null)
        {
            return new UserScriptCatalogResult.Refused(failure.Value);
        }

        if (edit.Revision != _settings.Revision)
        {
            return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.StaleRevision);
        }

        failure = ValidateGlobals(edit.Entries);
        if (failure is not null)
        {
            return new UserScriptCatalogResult.Refused(failure.Value);
        }

        _settings = new(edit.Entries, checked(_settings.Revision + 1));
        return await ReadCatalogAsync([], CancellationToken.None).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptCatalogResult> RemoveAsync(UserScriptIdentity script, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        _ = await _lastRun.ConfigureAwait(false);
        UserScriptStoreFailure? failure = WriteFailure(cancellationToken);
        if (failure is not null)
        {
            return new UserScriptCatalogResult.Refused(failure.Value);
        }

        UserScriptCatalogEntry? entry = _entries.FirstOrDefault(item => item.Script == script);
        if (entry is null)
        {
            return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.NotFound);
        }

        if (!entry.UsedByRules.IsEmpty || _settings.Entries.Any(item => item.Script == script))
        {
            return new UserScriptCatalogResult.Refused(UserScriptStoreFailure.InUse, entry.UsedByRules);
        }

        _sources = _sources.Remove(script);
        _entries = _entries.Remove(entry);
        _settings = _settings with { Revision = checked(_settings.Revision + 1) };
        return await ReadCatalogAsync([], CancellationToken.None).ConfigureAwait(false);
    }

    private UserScriptStoreFailure? WriteFailure(CancellationToken cancellationToken)
    {
        return cancellationToken.IsCancellationRequested ? UserScriptStoreFailure.Unavailable : _refusal;
    }

    private UserScriptStoreFailure? ValidateGlobals(ImmutableArray<UserScriptGlobalEntry> entries)
    {
        if (entries.IsDefault)
        {
            return UserScriptStoreFailure.InvalidGlobals;
        }

        HashSet<UserScriptIdentity> seen = [];
        foreach (UserScriptGlobalEntry entry in entries)
        {
            if (entry is null || entry.Script is null)
            {
                return UserScriptStoreFailure.InvalidGlobals;
            }

            if (!seen.Add(entry.Script))
            {
                return UserScriptStoreFailure.DuplicateScript;
            }

            UserScriptCatalogEntry? imported = _entries.FirstOrDefault(item => item.Script == entry.Script);
            if (imported is null)
            {
                return UserScriptStoreFailure.NotFound;
            }

            if (entry.Timeout is { } timeout &&
                (timeout < TimeSpan.FromSeconds(1) || timeout > TimeSpan.FromSeconds(UserScriptLimits.MaximumTimeoutSeconds) ||
                timeout.Ticks % TimeSpan.TicksPerSecond != 0))
            {
                return UserScriptStoreFailure.InvalidTimeout;
            }

            if (entry.Interpreter is { } interpreterId)
            {
                UserScriptInterpreter? interpreter = _interpreters.FirstOrDefault(item => item.Id == interpreterId);
                if (interpreter is null)
                {
                    return UserScriptStoreFailure.InterpreterNotFound;
                }

                if (interpreter.Language != imported.Language)
                {
                    return UserScriptStoreFailure.InterpreterLanguageMismatch;
                }
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_refusal is { } failure)
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(failure));
        }

        if (name is null || !UserScriptIdentity.IsValidName(name) ||
            !(name.EndsWith(".py", StringComparison.Ordinal) || name.EndsWith(".ps1", StringComparison.Ordinal)) ||
            !string.Equals(Path.GetExtension(sourcePath), Path.GetExtension(name), StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.InvalidName));
        }

        if (sourcePath is not ("import.py" or "import.ps1"))
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.NotFound));
        }

        if (_sources.Keys.Any(script => script.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
            !script.Name.Equals(name, StringComparison.Ordinal)))
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.NameCaseConflict));
        }

        ImmutableArray<byte> bytes = Source(501);
        UserScriptIdentity script = Identity(name, bytes);
        if (!_sources.ContainsKey(script))
        {
            _sources = _sources.Add(script, bytes);
            _entries = _entries.Add(new UserScriptCatalogEntry(script,
                name.EndsWith(".py", StringComparison.Ordinal) ? UserScriptLanguage.Python : UserScriptLanguage.PowerShell, false, []));
            _settings = _settings with { Revision = checked(_settings.Revision + 1) };
        }

        return ValueTask.FromResult(UserScriptLibraryResult.Success(script, bytes.AsMemory()));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(identity);
        return ValueTask.FromResult(_refusal is { } failure ? UserScriptLibraryResult.Refused(failure)
            : _sources.TryGetValue(identity, out ImmutableArray<byte> bytes)
                ? UserScriptLibraryResult.Success(identity, bytes.AsMemory())
                : UserScriptLibraryResult.Refused(_sources.Keys.Any(script => script.Name == identity.Name)
                    ? UserScriptStoreFailure.HashMismatch : UserScriptStoreFailure.NotFound));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        cancellationToken.ThrowIfCancellationRequested();
        string normalized = NormalizeHash(sha256);
        return ValueTask.FromResult(_refusal is { } failure ? new UserScriptApprovalResult(false, failure)
            : new UserScriptApprovalResult(_approved.Contains(normalized)));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        cancellationToken.ThrowIfCancellationRequested();
        string normalized = NormalizeHash(sha256);
        if (_refusal is { } failure)
        {
            return ValueTask.FromResult(new UserScriptApprovalResult(false, failure));
        }

        if (_approved.Contains(normalized) != approved)
        {
            _settings = _settings with { Revision = checked(_settings.Revision + 1) };
        }
        _approved = approved ? _approved.Add(normalized) : _approved.Remove(normalized);
        return ValueTask.FromResult(new UserScriptApprovalResult(approved));
    }

    /// <inheritdoc />
    public async ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken)
    {
        return (await ReadApprovalAsync(sha256, cancellationToken)).Approved;
    }

    /// <inheritdoc />
    public async ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken)
    {
        UserScriptApprovalResult result = await SetApprovalAsync(sha256, true, cancellationToken);
        if (result.Failure is { } failure)
        {
            // The void port cannot return the failure; the adapter throws its own IOException here.
            throw new IOException($"Script approval could not be persisted: {failure}.");
        }
    }

    private static string NormalizeHash(string sha256)
    {
        return UserScriptIdentity.IsValidSha256(sha256)
            ? sha256.ToLowerInvariant()
            : throw new ArgumentException("An exact SHA-256 is required.", nameof(sha256));
    }

    private static ImmutableArray<byte> Source(int index)
    {
        return [.. Encoding.UTF8.GetBytes("print(" + UiPortSamples.Id(index) + ")\n")];
    }

    private static UserScriptIdentity Identity(string name, ImmutableArray<byte> bytes)
    {
        return new UserScriptIdentity(name, Convert.ToHexStringLower(SHA256.HashData(bytes.AsSpan())));
    }

    private static UserScriptSequenceStep Step(UserScriptCatalogEntry entry)
    {
        using JsonDocument parameters = JsonDocument.Parse("{}");
        return new UserScriptSequenceStep(entry.Script, entry.Language, parameters.RootElement);
    }

    private async Task<RuleRunScriptAudit?> CreateLastRunAsync(UserScriptSequenceStep step)
    {
        UserScriptSequence sequence = new(new AuditHost(), this, this);
        UserScriptSequenceRequest request = new(UserScriptRuleKind.User, new ReadOnlyMemory<byte>([0]),
            [], [], [step], [], UiPortSamples.MapScriptBytesAsync, UiPortSamples.CreateScriptRequest,
            allowedScriptHashes: [step.Script.Sha256]);
        UserScriptSequenceResult result = await sequence.RunAsync(request, CancellationToken.None).ConfigureAwait(false);
        return new RuleRunScriptAudit([.. result.Audit]);
    }

    private sealed class AuditHost : IUserScriptHost
    {
        public ValueTask<UserScriptOutcome> RunUserScriptAsync(UserScriptRequest request, CancellationToken cancellationToken)
        {
            UserScriptExecutionAudit execution = new(request.Script, request.Phase, request.StepNumber, request.Parameters,
                new ExternalProcessInvocation("python", "staging", [request.Script.Name]), null, 0, TimeSpan.Zero,
                string.Empty, UiPortSamples.BaseHash, UiPortSamples.OtherHash);
            UserScriptOutcome outcome = UserScriptOutcome.FromAudit(new ReadOnlyMemory<byte>([0, 1]),
                new UserScriptMutationAudit(1, [new UserScriptRange("work", 1, 2)],
                    [new UserScriptRange("work", 1, 2)], ["source"]), execution,
                [new UserScriptWarning(UserScriptWarningCode.Script, "Inspect this synthetic output.")], []);
            return ValueTask.FromResult(outcome);
        }
    }
}
