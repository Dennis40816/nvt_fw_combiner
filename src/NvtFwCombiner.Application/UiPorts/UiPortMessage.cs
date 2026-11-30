// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>A localization key and unformatted typed arguments; never executable policy.</summary>
public sealed record UiPortMessage(string Code, ImmutableDictionary<string, RuleValue> Arguments);

/// <summary>A logical source reference and one-based location; null means unavailable, never guessed.</summary>
public sealed record IcFileLocation(string File, int? Line, int? Column);

/// <summary>A field-local issue with a stable code and localization arguments.</summary>
public sealed record UiPortFieldIssue(string FieldId, UiPortMessage Message);
