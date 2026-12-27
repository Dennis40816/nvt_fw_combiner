using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Bilingual copy for the optional script settings surface.</summary>
internal sealed class ScriptTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    public string Navigation => _text.Get("ScriptNavigation");
    public string Globals => _text.Get("ScriptGlobals");
    public string Explanation => _text.Get("ScriptExplanation");
    public string Add => _text.Get("ScriptAdd");
    public string Script => _text.Get("ScriptLabel");
    public string Permission => _text.Get("ScriptPermission");
    public string Timeout => _text.Get("ScriptTimeout");
    public string Allowed => _text.Get("ScriptAllowed");
    public string Asks => _text.Get("ScriptAsks");
    public string Drag => _text.Get("ScriptDrag");
    public string Remove => _text.Get("ScriptRemove");
    public string Interpreter => _text.Get("ScriptInterpreter");
    public string Version => _text.Get("VersionLabel");
    public string Interpreters => _text.Get("ScriptInterpreters");
    public string InterpreterSettingsUnavailable => _text.Get("ScriptInterpreterSettingsUnavailable");
    public string Unavailable => _text.Get("UnavailableLabel");
    public string Loading => _text.Get("ScriptLoading");
    public string Empty => _text.Get("ScriptEmpty");
    public string StaleReloaded => _text.Get("ScriptStaleReloaded");
    public string MissingInterpreterFor(string names)
    {
        return _text.Format("ScriptMissingInterpreter", names);
    }
    public string Automatic => _text.Get("ScriptAutomatic");
    public string BrowseInterpreter => _text.Get("ScriptBrowseInterpreter");
    public string ClearInterpreter => _text.Get("ScriptClearInterpreter");
    public string Save => _text.Get("ScriptSave");
    public string Cancel => _text.Get("CancelLabel");
    public string InterpreterSettingsReloaded => _text.Get("ScriptInterpreterSettingsReloaded");

    public string Failure(UserScriptStoreFailure failure, string? fileName = null, string? timeout = null, UserScriptLanguage? language = null)
    {
        string facts = language is { } value
            ? _text.Format("ScriptInterpreterPathFacts", value, fileName) + "\n"
            : timeout is not null
                ? _text.Format("ScriptTimeoutFacts", fileName, timeout) + "\n"
                : _text.FileFact(fileName) is { } file ? file + "\n" : string.Empty;
        return failure switch
        {
            UserScriptStoreFailure.InvalidName => _text.Format("ScriptFailureInvalidName", facts),
            UserScriptStoreFailure.NameCaseConflict => _text.Format("ScriptFailureNameCaseConflict", facts),
            UserScriptStoreFailure.UnsafePath => _text.Format("ScriptFailureUnsafePath", facts),
            UserScriptStoreFailure.TooLarge => _text.Format("ScriptFailureTooLarge", facts),
            UserScriptStoreFailure.NotFound => _text.Format("ScriptFailureNotFound", facts),
            UserScriptStoreFailure.HashMismatch => _text.Get("ScriptFailureHashMismatch"),
            UserScriptStoreFailure.InvalidApprovalDocument => _text.Get("ScriptFailureInvalidApprovalDocument"),
            UserScriptStoreFailure.Unavailable => _text.Format("ScriptFailureUnavailable", fileName is null ? string.Empty : _text.Format("ScriptStorageFacts", fileName) + "\n"),
            UserScriptStoreFailure.StaleRevision => _text.Get("ScriptFailureStaleRevision"),
            UserScriptStoreFailure.DuplicateScript => _text.Format("ScriptFailureDuplicateScript", facts),
            UserScriptStoreFailure.InvalidTimeout => _text.Format("ScriptFailureInvalidTimeout", facts),
            UserScriptStoreFailure.InterpreterNotFound => _text.Format("ScriptFailureInterpreterNotFound", facts),
            UserScriptStoreFailure.InterpreterLanguageMismatch => _text.Format("ScriptFailureInterpreterLanguageMismatch", facts),
            UserScriptStoreFailure.InUse => _text.Get("ScriptFailureInUse"),
            UserScriptStoreFailure.InvalidGlobals => _text.Format("ScriptFailureInvalidGlobals", facts),
            UserScriptStoreFailure.InvalidInterpreterPath => _text.Format("ScriptFailureInvalidInterpreterPath", facts),
            _ => failure.ToString(),
        };
    }
}
