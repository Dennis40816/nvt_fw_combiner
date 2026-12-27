using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>A refused catalog read names what the producer refused, in both languages.</summary>
    [AvaloniaTheory]
    [InlineData(UserScriptStoreFailure.InterpreterLanguageMismatch, "check.py", "The interpreter language does not match the script.\nFile: check.py\nChoose an interpreter for the script language.", "解譯器語言與指令碼不符。\n檔案：check.py\n請選擇適用於指令碼語言的解譯器。")]
    [InlineData(UserScriptStoreFailure.InterpreterNotFound, "check.py", "The required interpreter is unavailable.\nFile: check.py\nOpen Interpreters and choose an installed interpreter.", "所需的解譯器無法使用。\n檔案：check.py\n請開啟「解譯器」並選擇已安裝的解譯器。")]
    [InlineData(UserScriptStoreFailure.InvalidGlobals, "script-globals.json", "The global script list is unavailable.\nFile: script-globals.json\nCheck or repair this file, then reload the list.", "全域指令碼清單無法使用。\n檔案：script-globals.json\n請檢查或修復此檔案，再重新載入清單。")]
    [InlineData(UserScriptStoreFailure.Unavailable, "script-data", "Script storage is unavailable.\nFolder: script-data\nCheck access to the script storage folder.", "指令碼儲存空間無法使用。\n資料夾：script-data\n請檢查指令碼儲存資料夾的存取權限。")]
    public async Task CatalogRefusalRetainsProducerSubjectAcrossLanguageChanges(
        UserScriptStoreFailure failure, string subject, string english, string chinese)
    {
        RecordingCatalog catalog = new() { NextReadFailure = failure, NextReadSubject = subject };
        ShellLanguage language = ShellLanguage.English;
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(language));

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal(english, vm.Notice);
        language = ShellLanguage.ChineseTraditional;
        vm.RefreshText();
        Assert.Equal(chinese, vm.Notice);
        Assert.Equal(1, catalog.Reads);
    }

    /// <summary>A refused interpreter path stays in the notice after read and save.</summary>
    [AvaloniaTheory]
    [InlineData(UserScriptLanguage.Python, "python.exe", "The interpreter path cannot be used.\nPython: python.exe\nChoose an installed interpreter executable.", "解譯器路徑無法使用。\nPython：python.exe\n請選擇已安裝的解譯器執行檔。")]
    [InlineData(UserScriptLanguage.PowerShell, "pwsh.exe", "The interpreter path cannot be used.\nPowerShell: pwsh.exe\nChoose an installed interpreter executable.", "解譯器路徑無法使用。\nPowerShell：pwsh.exe\n請選擇已安裝的解譯器執行檔。")]
    public async Task InterpreterReadAndSaveRefusalsRetainRejectedPath(
        UserScriptLanguage interpreterLanguage, string path, string english, string chinese)
    {
        UserScriptInterpreterSettingsResult.Refused refusal = new(UserScriptStoreFailure.InvalidInterpreterPath)
        {
            Language = interpreterLanguage,
            Path = path,
        };
        RecordingInterpreterSettings settings = new() { Refusal = refusal };
        ShellLanguage language = ShellLanguage.English;
        ScriptSettingsViewModel scripts = new(new RecordingCatalog(), () => ShellTextResources.For(language));
        ScriptInterpretersViewModel editor = new(settings, scripts, () => ShellTextResources.For(language), static () => { });

        await editor.LoadCommand.ExecuteAsync(null);
        Assert.Equal(english, editor.Notice);
        language = ShellLanguage.ChineseTraditional;
        editor.RefreshText();
        Assert.Equal(chinese, editor.Notice);

        settings.Refusal = null;
        await editor.LoadCommand.ExecuteAsync(null);
        settings.Refusal = refusal;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(chinese, editor.Notice);
        language = ShellLanguage.English;
        editor.RefreshText();
        Assert.Equal(english, editor.Notice);
        _ = Assert.Single(settings.Saves);
        editor.ReportUnavailable();
        Assert.Equal("Script storage is unavailable.\nCheck access to the script storage folder.", editor.Notice);

        RecordingCatalog catalog = new()
        {
            NextReadFailure = refusal.Failure,
            NextReadSubject = path,
            NextReadLanguage = interpreterLanguage,
        };
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(language));
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Equal(english, vm.Notice);
        language = ShellLanguage.ChineseTraditional;
        vm.RefreshText();
        Assert.Equal(chinese, vm.Notice);
    }
}
