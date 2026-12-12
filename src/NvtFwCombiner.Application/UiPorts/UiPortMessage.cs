// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>Retains scalar kind; boolean true, integer 1 and string 1 are distinct.</summary>
public abstract record RuleValue
{
    private RuleValue() { }
    /// <summary>A literal string value.</summary>
    public sealed record Text(string Value) : RuleValue;
    /// <summary>A boolean value.</summary>
    public sealed record Flag(bool Value) : RuleValue;
    /// <summary>An integer value.</summary>
    public sealed record Number(long Value) : RuleValue;
}

/// <summary>A localization key and unformatted typed arguments; never executable policy.</summary>
public sealed record UiPortMessage(string Code, ImmutableDictionary<string, RuleValue> Arguments);

/// <summary>A logical source reference and one-based location; null means unavailable, never guessed.</summary>
public sealed record IcFileLocation(string File, int? Line, int? Column);

/// <summary>A field-local issue with a stable code and localization arguments.</summary>
public sealed record UiPortFieldIssue(string FieldId, UiPortMessage Message);
