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

/// <summary>One IC unit's file state; shared source paths do not collapse declared IC identities.</summary>
public sealed record IcFileState(string IcId, string File, IcFileOrigin Origin,
    ImmutableArray<IcFileValueChange> Changes)
{
    /// <summary>Declared provenance, independent of byte equality.</summary>
    public bool IsUserModified => Origin != IcFileOrigin.BuiltIn;
}

/// <summary>A located loader refusal or notice, retaining the canonical issue code and arguments.</summary>
public sealed record IcFileLoadProblem(IcFileLocation Location, UiPortMessage Message);

/// <summary>One coherent publication; failed reloads retain the last-good files and publish problems.</summary>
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
