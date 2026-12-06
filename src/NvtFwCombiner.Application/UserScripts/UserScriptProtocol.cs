// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Supported user-script interpreters; executable commands are never accepted from a rule.</summary>
public enum UserScriptLanguage
{
    /// <summary>A Python source file.</summary>
    Python,
    /// <summary>A PowerShell source file.</summary>
    PowerShell,
}

/// <summary>The placement selected by the user-rule executor.</summary>
public enum UserScriptPhase
{
    /// <summary>Processes an input-slot copy before composition.</summary>
    Pre,
    /// <summary>Processes the current composed image.</summary>
    Post,
    /// <summary>Processes a user-rule result after its local steps.</summary>
    Global,
}

/// <summary>Canonical region visibility supplied by the caller, never inferred by the adapter.</summary>
public enum UserScriptRegionAccess
{
    /// <summary>The region is available for writing.</summary>
    Write,
    /// <summary>The region is available for inspection.</summary>
    ReadOnly,
    /// <summary>The helper must not expose this region.</summary>
    Hidden,
}

/// <summary>A script's imported name and exact content identity. Run-local consent is keyed by SHA-256.</summary>
public sealed record UserScriptIdentity
{
    /// <summary>Creates a safe imported filename and normalized SHA-256 pair.</summary>
    public UserScriptIdentity(string name, string sha256)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        if (!IsValidName(name))
        {
            throw new ArgumentException("Script name must be a plain filename.", nameof(name));
        }

        if (!IsValidSha256(sha256))
        {
            throw new ArgumentException("Script identity requires a SHA-256 hex digest.", nameof(sha256));
        }

        Name = name;
        Sha256 = sha256.ToLowerInvariant();
    }

    /// <summary>Imported script filename.</summary>
    public string Name { get; }
    /// <summary>Exact content digest in lowercase hexadecimal.</summary>
    public string Sha256 { get; }

    /// <summary>Admits only a complete SHA-256 hexadecimal digest, without whitespace or prefixes.</summary>
    public static bool IsValidSha256([NotNullWhen(true)] string? value)
    {
        return value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
    }

    internal static FrozenSet<string> OwnAllowedHashes(IEnumerable<string>? hashes)
    {
        string[] snapshot = hashes?.ToArray() ?? [];
        return snapshot.Any(static hash => !IsValidSha256(hash))
            ? throw new ArgumentException("A script grant must contain exactly 64 hexadecimal characters.", nameof(hashes))
            : snapshot.Select(static hash => hash.ToLowerInvariant()).ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Shared admission for a plain imported filename, independent of source language.</summary>
    public static bool IsValidName(string? name)
    {
        return name is not null && UserScriptRequest.IsPlainId(name) && name.Length <= 120;
    }
}

/// <summary>A checked half-open range in an explicitly named address space.</summary>
public sealed record UserScriptRange
{
    /// <summary>Creates a range; work.bin uses the address space <c>work</c>.</summary>
    public UserScriptRange(string addressSpace, long start, long end)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpace);
        _ = ByteRange.FromStartEndExclusive(start, end);
        AddressSpace = addressSpace;
        Start = start;
        End = end;
    }

    /// <summary>Named byte-address space.</summary>
    public string AddressSpace { get; }
    /// <summary>Inclusive byte offset.</summary>
    public long Start { get; }
    /// <summary>Exclusive byte offset.</summary>
    public long End { get; }
}

/// <summary>User-rule identity for reporting; FileName is a display name, never an executable path.</summary>
public sealed record UserScriptRule(string Id, string FileName);

/// <summary>A canonical region and its admitted access.</summary>
public sealed record UserScriptRegion(string Name, UserScriptRange Range, UserScriptRegionAccess Access);

/// <summary>A declared field location and decoded value; null means the field could not be read.</summary>
public sealed record UserScriptField(string Name, UserScriptRange? Range, JsonElement? Value);

/// <summary>Immutable input-slot copy. The host never imports changes to its staged file.</summary>
public sealed class UserScriptInput
{
    /// <summary>Creates an input snapshot with a safe slot identifier.</summary>
    public UserScriptInput(string slot, ReadOnlyMemory<byte> bytes)
    {
        if (!IsValidSlot(slot))
        {
            throw new ArgumentException("Input slot must be a plain identifier.", nameof(slot));
        }

        Slot = slot;
        Bytes = bytes.ToArray();
    }

    /// <summary>Slot identity used for inputs/&lt;slot&gt;.bin.</summary>
    public string Slot { get; }
    /// <summary>Owned original bytes.</summary>
    public ReadOnlyMemory<byte> Bytes { get; }

    internal static string? FindUnsupportedSlot(IEnumerable<string> slots)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        return slots.FirstOrDefault(slot => !IsValidSlot(slot) || !seen.Add(slot));
    }

    private static bool IsValidSlot(string? slot)
    {
        return slot is { Length: <= 120 } && UserScriptRequest.IsPlainId(slot);
    }
}

/// <summary>Settings-selected interpreter paths; null uses platform discovery. Values are single executable paths.</summary>
public sealed record UserScriptInterpreterSettings(string? PythonPath = null, string? PowerShellPath = null);

/// <summary>Protocol bounds shared by request admission, adapter and documentation.</summary>
public static class UserScriptLimits
{
    /// <summary>Maximum UTF-8 result.json length, including whitespace.</summary>
    public const int MaximumResultBytes = 64 * 1024;
    /// <summary>Default script timeout in seconds.</summary>
    public const int DefaultTimeoutSeconds = 60;
    /// <summary>Maximum script timeout in seconds.</summary>
    public const int MaximumTimeoutSeconds = 600;
    /// <summary>Maximum retained UTF-8 stderr tail in audit evidence.</summary>
    public const int MaximumStandardErrorBytes = 4 * 1024;
}
