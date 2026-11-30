// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;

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
                [.. _entries.Select(Step)], skippedGlobals, lastRun));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.Unavailable));
        }

        if (_refusal is { } failure)
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(failure));
        }

        if (name is null || !UserScriptIdentity.IsValidName(name) || !(name.EndsWith(".py", StringComparison.Ordinal) || name.EndsWith(".ps1", StringComparison.Ordinal)))
        {
            return ValueTask.FromResult(UserScriptLibraryResult.Refused(UserScriptStoreFailure.InvalidName));
        }

        if (sourcePath != "import.py")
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
        }

        return ValueTask.FromResult(UserScriptLibraryResult.Success(script, bytes.AsMemory()));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return ValueTask.FromResult(cancellationToken.IsCancellationRequested
            ? UserScriptLibraryResult.Refused(UserScriptStoreFailure.Unavailable)
            : _refusal is { } failure ? UserScriptLibraryResult.Refused(failure)
            : _sources.TryGetValue(identity, out ImmutableArray<byte> bytes)
                ? UserScriptLibraryResult.Success(identity, bytes.AsMemory())
                : UserScriptLibraryResult.Refused(_sources.Keys.Any(script => script.Name == identity.Name)
                    ? UserScriptStoreFailure.HashMismatch : UserScriptStoreFailure.NotFound));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(cancellationToken.IsCancellationRequested
            ? new UserScriptApprovalResult(false, UserScriptStoreFailure.Unavailable)
            : _refusal is { } failure ? new UserScriptApprovalResult(false, failure)
            : sha256 is null || !UserScriptIdentity.IsValidSha256(sha256) ? new UserScriptApprovalResult(false, UserScriptStoreFailure.InvalidApprovalDocument)
                : new UserScriptApprovalResult(_approved.Contains(sha256.ToLowerInvariant())));
    }

    /// <inheritdoc />
    public ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult(new UserScriptApprovalResult(false, UserScriptStoreFailure.Unavailable));
        }

        if (_refusal is not null || sha256 is null || !UserScriptIdentity.IsValidSha256(sha256))
        {
            return ValueTask.FromResult(new UserScriptApprovalResult(false,
                _refusal ?? UserScriptStoreFailure.InvalidApprovalDocument));
        }

        string normalized = sha256.ToLowerInvariant();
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
        _ = await SetApprovalAsync(sha256, true, cancellationToken);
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
