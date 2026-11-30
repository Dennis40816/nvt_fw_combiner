// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>Declared source provenance; user modification never grants support or certification.</summary>
public enum IcFileOrigin
{
    /// <summary>Packed source without a user shadow or applied override.</summary>
    BuiltIn,
    /// <summary>A user source shadows the packed source, even when its bytes are identical.</summary>
    UserFile,
    /// <summary>A user override supplies the value.</summary>
    Override,
}

/// <summary>One modified scalar projected from source marks and the override report; null denotes an absent value.</summary>
public sealed record IcFileValueChange(string FieldId, IcFileOrigin Origin, IcFileLocation Location,
    RuleValue? OldValue, RuleValue? NewValue);

/// <summary>
/// One IC unit's file state; shared source paths do not collapse declared IC identities. Origin covers
/// every source of the unit, including shared files: BuiltIn only when no source is shadowed and no
/// override is applied.
/// </summary>
public sealed record IcFileState(string IcId, string File, IcFileOrigin Origin,
    ImmutableArray<IcFileValueChange> Changes)
{
    /// <summary>Declared provenance, independent of byte equality.</summary>
    public bool IsUserModified => Origin != IcFileOrigin.BuiltIn;
}

/// <summary>Whether a load problem kept the last-good files or accompanied an adopted reload.</summary>
public enum IcFileLoadProblemKind
{
    /// <summary>The reload was refused and the last-good files stay published.</summary>
    Refusal,
    /// <summary>The reload was adopted; the located source was not applied, for example after a base change.</summary>
    Notice,
}

/// <summary>A located loader refusal or notice, retaining the canonical issue code and arguments.</summary>
public sealed record IcFileLoadProblem(IcFileLocation Location, UiPortMessage Message,
    IcFileLoadProblemKind Kind = IcFileLoadProblemKind.Refusal);

/// <summary>One coherent publication; refused reloads retain the last-good files, adopted reloads can carry notices.</summary>
public sealed record IcFileStateSnapshot(ImmutableArray<IcFileState> Files,
    ImmutableArray<IcFileLoadProblem> Problems);

/// <summary>Application snapshot seam over the IC tree reload; adapters own observation and IO.</summary>
public interface IIcFileStateSession
{
    /// <summary>Queries the current immutable publication without reading files again.</summary>
    IcFileStateSnapshot Current { get; }

    /// <summary>Publishes once after adoption; observers cannot break publication or other observers.</summary>
    event EventHandler<IcFileStateSnapshot>? Changed;

    /// <summary>Reloads one atomic source batch; expected failures appear in Problems, never as exceptions.</summary>
    ValueTask<IcFileStateSnapshot> ReloadAsync(CancellationToken cancellationToken);
}
