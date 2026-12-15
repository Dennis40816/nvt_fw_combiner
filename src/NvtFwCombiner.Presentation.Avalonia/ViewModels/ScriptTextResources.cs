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
    public string ExecutionDisabled => _text.Get("ScriptExecutionDisabled");
    public string StaleReloaded => _text.Get("ScriptStaleReloaded");
    public string MissingInterpreter => _text.Get("ScriptMissingInterpreter");
    public string Automatic => _text.Get("ScriptAutomatic");
    public string BrowseInterpreter => _text.Get("ScriptBrowseInterpreter");
    public string ClearInterpreter => _text.Get("ScriptClearInterpreter");
    public string Save => _text.Get("ScriptSave");
    public string Cancel => _text.Get("CancelLabel");
    public string InterpreterSettingsReloaded => _text.Get("ScriptInterpreterSettingsReloaded");

    public string Failure(UserScriptStoreFailure failure)
    {
        return failure switch
        {
            UserScriptStoreFailure.InvalidName => _text.Get("ScriptFailureInvalidName"),
            UserScriptStoreFailure.NameCaseConflict => _text.Get("ScriptFailureNameCaseConflict"),
            UserScriptStoreFailure.UnsafePath => _text.Get("ScriptFailureUnsafePath"),
            UserScriptStoreFailure.TooLarge => _text.Get("ScriptFailureTooLarge"),
            UserScriptStoreFailure.NotFound => _text.Get("ScriptFailureNotFound"),
            UserScriptStoreFailure.HashMismatch => _text.Get("ScriptFailureHashMismatch"),
            UserScriptStoreFailure.InvalidApprovalDocument => _text.Get("ScriptFailureInvalidApprovalDocument"),
            UserScriptStoreFailure.Unavailable => _text.Get("ScriptFailureUnavailable"),
            UserScriptStoreFailure.StaleRevision => _text.Get("ScriptFailureStaleRevision"),
            UserScriptStoreFailure.DuplicateScript => _text.Get("ScriptFailureDuplicateScript"),
            UserScriptStoreFailure.InvalidTimeout => _text.Get("ScriptFailureInvalidTimeout"),
            UserScriptStoreFailure.InterpreterNotFound => _text.Get("ScriptFailureInterpreterNotFound"),
            UserScriptStoreFailure.InterpreterLanguageMismatch => _text.Get("ScriptFailureInterpreterLanguageMismatch"),
            UserScriptStoreFailure.InUse => _text.Get("ScriptFailureInUse"),
            UserScriptStoreFailure.InvalidGlobals => _text.Get("ScriptFailureInvalidGlobals"),
            UserScriptStoreFailure.InvalidInterpreterPath => _text.Get("ScriptFailureInvalidInterpreterPath"),
            _ => failure.ToString(),
        };
    }
}
