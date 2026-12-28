// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Language-level interpreter settings, independent of global rows and dormant script execution.</summary>
public interface IUserScriptInterpreterSettingsRepository
{
    /// <summary>Reads paths and the shared catalog revision without starting a process. Null paths select discovery.</summary>
    ValueTask<UserScriptInterpreterSettingsResult> ReadInterpreterSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a complete settings replacement against the shared revision without starting a process.
    /// Paths must be null or fully qualified. Invalid paths and stale revisions cannot change stored settings.
    /// Cancellation is a typed Unavailable result, as for catalog settings operations.
    /// </summary>
    ValueTask<UserScriptInterpreterSettingsResult> SaveInterpreterSettingsAsync(
        UserScriptInterpreterSettingsEdit edit, CancellationToken cancellationToken);
}

/// <summary>Complete language-level settings and the shared catalog revision they were read from.</summary>
public sealed record UserScriptInterpreterSettingsEdit(UserScriptInterpreterSettings Settings, long Revision);

/// <summary>Closed settings outcomes; a refusal never carries usable settings.</summary>
public abstract record UserScriptInterpreterSettingsResult
{
    private UserScriptInterpreterSettingsResult() { }

    /// <summary>Stored settings and their shared catalog revision.</summary>
    public sealed record Ready(UserScriptInterpreterSettings Settings, long Revision) : UserScriptInterpreterSettingsResult;

    /// <summary>A typed refusal without a settings receipt.</summary>
    public sealed record Refused(UserScriptStoreFailure Failure) : UserScriptInterpreterSettingsResult
    {
        /// <summary>Rejected configured path and its language, when known by the producer.</summary>
        public string? Path { get; init; }
        /// <summary>Language of the rejected configured path.</summary>
        public UserScriptLanguage? Language { get; init; }
    }
}
