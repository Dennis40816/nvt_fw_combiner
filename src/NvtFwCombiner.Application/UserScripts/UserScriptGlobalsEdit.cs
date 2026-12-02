// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Opaque application interpreter identity; it is never an executable path.</summary>
public sealed record UserScriptInterpreterId(string Value);

/// <summary>A known Python or PowerShell interpreter; null version means it has not been probed.</summary>
public sealed record UserScriptInterpreter(UserScriptInterpreterId Id, UserScriptLanguage Language,
    string Name, string? Version);

/// <summary>
/// One ordered global setting. Null timeout uses the host default; null interpreter selects
/// automatically. Explicit timeouts must be whole seconds between one second and the host
/// maximum, inclusive. The host runs whole seconds, so a fraction is refused and never rounded.
/// </summary>
public sealed record UserScriptGlobalEntry(UserScriptIdentity Script, TimeSpan? Timeout = null,
    UserScriptInterpreterId? Interpreter = null);

/// <summary>
/// Complete replacement list in execution order and the revision it was read from.
/// A default Entries array is invalid; an empty array intentionally removes all globals.
/// Revision changes on library, approval, global or interpreter settings mutations; run-local skips do not change it.
/// </summary>
public sealed record UserScriptGlobalsEdit(ImmutableArray<UserScriptGlobalEntry> Entries, long Revision);
