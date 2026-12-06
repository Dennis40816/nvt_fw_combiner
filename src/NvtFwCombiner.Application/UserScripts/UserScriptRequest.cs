// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;
using System.Text.Json;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>One admitted user-rule invocation. Production rule selection is outside this protocol contract.</summary>
public sealed class UserScriptRequest
{
    /// <summary>Creates owned snapshots; writable and region ranges are half-open offsets in work.bin.</summary>
    public UserScriptRequest(
        string runId,
        string ic,
        UserScriptRule rule,
        int stepNumber,
        UserScriptPhase phase,
        JsonElement parameters,
        UserScriptIdentity script,
        UserScriptLanguage language,
        ReadOnlyMemory<byte> scriptBytes,
        ReadOnlyMemory<byte> workBytes,
        IEnumerable<UserScriptRegion> regions,
        IEnumerable<UserScriptField> fields,
        IEnumerable<UserScriptInput> inputs,
        IEnumerable<UserScriptRange> writable,
        int timeoutSeconds = UserScriptLimits.DefaultTimeoutSeconds,
        IEnumerable<string>? allowedScriptHashes = null,
        long? expectedSettingsRevision = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ic);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(writable);
        if (!IsPlainId(runId) || runId.Length > 120 || runId.StartsWith("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Run id must be a plain identifier.", nameof(runId));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(stepNumber);
        if (!Enum.IsDefined(phase) || !Enum.IsDefined(language))
        {
            throw new ArgumentException("Unsupported script phase or language.");
        }

        if (timeoutSeconds is <= 0 or > UserScriptLimits.MaximumTimeoutSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        }

        if (parameters.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Step parameters must be a JSON object.", nameof(parameters));
        }

        RunId = runId;
        Ic = ic;
        Rule = rule;
        StepNumber = stepNumber;
        Phase = phase;
        Parameters = parameters.Clone();
        Script = script;
        Language = language;
        ScriptBytes = scriptBytes.ToArray();
        WorkBytes = workBytes.ToArray();
        Regions = Array.AsReadOnly(regions.ToArray());
        Fields = Array.AsReadOnly(fields.Select(field => field with { Value = field.Value?.Clone() }).ToArray());
        Inputs = Array.AsReadOnly(inputs.ToArray());
        Writable = Array.AsReadOnly(writable.ToArray());
        TimeoutSeconds = timeoutSeconds;
        AllowedScriptHashes = UserScriptIdentity.OwnAllowedHashes(allowedScriptHashes);
        ExpectedSettingsRevision = expectedSettingsRevision;
        if (UserScriptInput.FindUnsupportedSlot(Inputs.Select(static input => input.Slot)) is not null ||
            Regions.Select(region => region.Name).Distinct(StringComparer.Ordinal).Count() != Regions.Count ||
            Fields.Select(field => field.Name).Distinct(StringComparer.Ordinal).Count() != Fields.Count)
        {
            throw new ArgumentException("Input slots, regions and fields must have unique names.");
        }

        if (Regions.Any(region => !Enum.IsDefined(region.Access)) ||
            Regions.Select(region => region.Range).Concat(Fields.Select(field => field.Range).OfType<UserScriptRange>()).Concat(Writable)
                .Any(range => range.AddressSpace != "work" || range.End > OutputLength))
        {
            throw new ArgumentException("Ranges must fit the initial work address space and access must be supported.");
        }
    }

    /// <summary>Private staging run identity.</summary>
    public string RunId { get; }
    /// <summary>Declared IC name.</summary>
    public string Ic { get; }
    /// <summary>User-rule reporting identity.</summary>
    public UserScriptRule Rule { get; }
    /// <summary>Zero-based step number.</summary>
    public int StepNumber { get; }
    /// <summary>Pre, post or global placement.</summary>
    public UserScriptPhase Phase { get; }
    /// <summary>Owned JSON object supplied as step parameters.</summary>
    public JsonElement Parameters { get; }
    /// <summary>Imported script identity requiring approval.</summary>
    public UserScriptIdentity Script { get; }
    /// <summary>Selected interpreter family.</summary>
    public UserScriptLanguage Language { get; }
    /// <summary>Owned script source; verified and staged before execution.</summary>
    public ReadOnlyMemory<byte> ScriptBytes { get; }
    /// <summary>Owned input-slot copy for pre, or composed image for post/global.</summary>
    public ReadOnlyMemory<byte> WorkBytes { get; }
    /// <summary>The sole output keyword for the current work.bin image.</summary>
    public const string OutputKeyword = "work";
    /// <summary>Canonical region facts, including access.</summary>
    public IReadOnlyList<UserScriptRegion> Regions { get; }
    /// <summary>Canonical field facts with decoded values.</summary>
    public IReadOnlyList<UserScriptField> Fields { get; }
    /// <summary>Read-only input snapshots.</summary>
    public IReadOnlyList<UserScriptInput> Inputs { get; }
    /// <summary>Declared writable ranges in work.bin.</summary>
    public IReadOnlyList<UserScriptRange> Writable { get; }
    /// <summary>Initial work.bin length; a usable script may change it with a warning.</summary>
    public long OutputLength => WorkBytes.Length;
    /// <summary>Admitted timeout in seconds, from 1 through 600.</summary>
    public int TimeoutSeconds { get; }

    /// <summary>Exact-hash consent for this invocation only; execution never persists these grants.</summary>
    public FrozenSet<string> AllowedScriptHashes { get; }

    /// <summary>Confirmed catalog revision required by a settings-backed invocation; never an executable path.</summary>
    public long? ExpectedSettingsRevision { get; }

    internal static bool IsPlainId(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && value is not ("." or "..") &&
            value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
    }
}
