// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;
using System.Text.Json;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Declared rule authority; built-in rules can never execute user or global scripts.</summary>
public enum UserScriptRuleKind
{
    /// <summary>A user-authored rule.</summary>
    User,
    /// <summary>Any built-in rule, including Standard, AB and Replace.</summary>
    BuiltIn,
}

/// <summary>One ordered script reference; executable paths and source bytes come from other owners.</summary>
public sealed class UserScriptSequenceStep
{
    /// <summary>Creates an owned, typed step definition.</summary>
    public UserScriptSequenceStep(UserScriptIdentity script, UserScriptLanguage language, JsonElement parameters,
        int timeoutSeconds = UserScriptLimits.DefaultTimeoutSeconds)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (!Enum.IsDefined(language) || parameters.ValueKind != JsonValueKind.Object ||
            timeoutSeconds is <= 0 or > UserScriptLimits.MaximumTimeoutSeconds)
        {
            throw new ArgumentException("A script step requires supported language, object parameters and bounded timeout.");
        }

        Script = script;
        Language = language;
        Parameters = parameters.Clone();
        TimeoutSeconds = timeoutSeconds;
    }

    /// <summary>Exact imported name and hash.</summary>
    public UserScriptIdentity Script { get; }
    /// <summary>Admitted interpreter family.</summary>
    public UserScriptLanguage Language { get; }
    /// <summary>Owned script parameters.</summary>
    public JsonElement Parameters { get; }
    /// <summary>Per-invocation timeout.</summary>
    public int TimeoutSeconds { get; }
}

/// <summary>Current immutable stage input supplied to the caller's canonical request builder.</summary>
public sealed record UserScriptSequenceInvocation(
    UserScriptSequenceStep Step,
    UserScriptPhase Phase,
    int StepNumber,
    ReadOnlyMemory<byte> ScriptBytes,
    ReadOnlyMemory<byte> WorkBytes);

/// <summary>A mapping stage supplies bytes or a typed refusal; it never publishes partial output.</summary>
public sealed class UserScriptMappingResult
{
    private UserScriptMappingResult(ReadOnlyMemory<byte> bytes, string? failureCode)
    {
        Bytes = bytes.ToArray();
        FailureCode = failureCode;
    }

    /// <summary>Owned composed bytes on success.</summary>
    public ReadOnlyMemory<byte> Bytes { get; }
    /// <summary>Stable caller-owned mapping failure code, or null on success.</summary>
    public string? FailureCode { get; }

    /// <summary>Returns a successful mapping stage, including an intentionally empty image.</summary>
    public static UserScriptMappingResult Success(ReadOnlyMemory<byte> bytes)
    {
        return new(bytes, null);
    }

    /// <summary>Returns a failure without partial bytes.</summary>
    public static UserScriptMappingResult Refused(string failureCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureCode);
        return new(ReadOnlyMemory<byte>.Empty, failureCode);
    }
}

/// <summary>Rule-neutral sequence inputs. Callbacks adapt existing composition and canonical protocol facts.</summary>
public sealed class UserScriptSequenceRequest
{
    /// <summary>Owns ordered steps, skip identities and initial bytes before any asynchronous work.</summary>
    public UserScriptSequenceRequest(UserScriptRuleKind ruleKind, ReadOnlyMemory<byte> initialBytes,
        IEnumerable<UserScriptSequenceStep> pre, IEnumerable<UserScriptSequenceStep> post,
        IEnumerable<UserScriptSequenceStep> global, IEnumerable<UserScriptIdentity> skippedGlobalScripts,
        Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<UserScriptMappingResult>> mapAsync,
        Func<UserScriptSequenceInvocation, UserScriptRequest> createRequest)
    {
        ArgumentNullException.ThrowIfNull(pre);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(global);
        ArgumentNullException.ThrowIfNull(skippedGlobalScripts);
        ArgumentNullException.ThrowIfNull(mapAsync);
        ArgumentNullException.ThrowIfNull(createRequest);
        if (!Enum.IsDefined(ruleKind))
        {
            throw new ArgumentOutOfRangeException(nameof(ruleKind));
        }

        RuleKind = ruleKind;
        InitialBytes = initialBytes.ToArray();
        Pre = Array.AsReadOnly(pre.ToArray());
        Post = Array.AsReadOnly(post.ToArray());
        Global = Array.AsReadOnly(global.ToArray());
        SkippedGlobalScripts = skippedGlobalScripts.ToFrozenSet();
        MapAsync = mapAsync;
        CreateRequest = createRequest;
    }

    /// <summary>Explicit rule authority.</summary>
    public UserScriptRuleKind RuleKind { get; }
    /// <summary>Caller-selected work bytes before pre scripts.</summary>
    public ReadOnlyMemory<byte> InitialBytes { get; }
    /// <summary>Ordered pre scripts.</summary>
    public IReadOnlyList<UserScriptSequenceStep> Pre { get; }
    /// <summary>Ordered post scripts.</summary>
    public IReadOnlyList<UserScriptSequenceStep> Post { get; }
    /// <summary>Ordered global scripts.</summary>
    public IReadOnlyList<UserScriptSequenceStep> Global { get; }
    /// <summary>Exact identities skipped by this rule.</summary>
    public IReadOnlySet<UserScriptIdentity> SkippedGlobalScripts { get; }
    /// <summary>Existing planner/executor stage, receiving the last pre script's bytes.</summary>
    public Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<UserScriptMappingResult>> MapAsync { get; }
    /// <summary>Builds canonical regions/inputs for the current bytes, including after length changes.</summary>
    public Func<UserScriptSequenceInvocation, UserScriptRequest> CreateRequest { get; }
}
