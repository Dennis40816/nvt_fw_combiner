using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real script operations carry their known file and draft facts into localized notices.</summary>
public sealed partial class ScriptSettingsTests
{
    /// <summary>A refused import shows the selected name and never the source folder.</summary>
    [AvaloniaTheory]
    [InlineData("English", "The script is unavailable.\nFile: missing.py\nAdd a readable script file.")]
    [InlineData("Traditional Chinese", "指令碼無法使用。\n檔案：missing.py\n請新增可讀取的指令碼檔案。")]
    public async Task ImportFailureNamesTheSelectedFile(string language, string expected)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(ShellTextResources.LanguageFromPreference(language)));
        await vm.LoadCommand.ExecuteAsync(null);

        await vm.ImportAsync("missing.py", @"C:\private\missing.py");

        Assert.Equal(expected, vm.Notice);
        Assert.DoesNotContain("private", vm.Notice, StringComparison.Ordinal);
    }

    /// <summary>Both parsing and typed limit refusals retain the exact submitted timeout as a fact.</summary>
    [AvaloniaTheory]
    [InlineData("English", "1.5", "Script: {0} · Entered timeout: 1.5", "The script timeout is invalid.", "Enter a whole number from 1 to 600 seconds.")]
    [InlineData("English", "601", "Script: {0} · Entered timeout: 601", "The script timeout is invalid.", "Enter a whole number from 1 to 600 seconds.")]
    [InlineData("Traditional Chinese", "1.5", "指令碼：{0} · 輸入的逾時值：1.5", "指令碼逾時值無效。", "請輸入 1 到 600 秒的整數。")]
    [InlineData("Traditional Chinese", "601", "指令碼：{0} · 輸入的逾時值：601", "指令碼逾時值無效。", "請輸入 1 到 600 秒的整數。")]
    public async Task TimeoutFailureNamesTheScriptAndSubmittedValue(
        string language, string draft, string facts, string title, string step)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(ShellTextResources.LanguageFromPreference(language)));
        await vm.LoadCommand.ExecuteAsync(null);
        ScriptGlobalRowViewModel row = vm.Rows[0];
        row.TimeoutText = draft;

        await vm.CommitTimeoutAsync(row);

        Assert.Equal(title + "\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, facts, row.Name) + "\n" + step, vm.Notice);
        Assert.Equal(draft, row.TimeoutText);
    }
    /// <summary>The missing-interpreter warning names the affected scripts supplied by the catalog.</summary>
    [AvaloniaTheory]
    [InlineData("English", "An interpreter required by a global script is unavailable.", "Scripts: ", "Open Interpreters and choose an installed interpreter.")]
    [InlineData("Traditional Chinese", "全域指令碼所需的解譯器無法使用。", "指令碼：", "請開啟「解譯器」並選擇已安裝的解譯器。")]
    public async Task MissingInterpreterNamesTheAffectedScripts(string language, string title, string label, string step)
    {
        RecordingCatalog catalog = new() { Interpreters = [] };
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(ShellTextResources.LanguageFromPreference(language)));
        string[] names = [.. (await SnapshotAsync(catalog)).Globals.Select(static entry => entry.Script.Name)];

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.ShowsMissingInterpreter);
        Assert.Equal(title + "\n" + label + string.Join(", ", names) + "\n" + step, vm.Notice);
    }
    /// <summary>An unsafe-location refusal keeps the selected filename and omits its private folder.</summary>
    [AvaloniaTheory]
    [InlineData("English", "This script location is unsafe.\nFile: added.py\nChoose a script in a regular local folder.")]
    [InlineData("Traditional Chinese", "此指令碼位置不安全。\n檔案：added.py\n請選擇一般本機資料夾中的指令碼。")]
    public async Task UnsafeLocationNamesTheImportedScript(string language, string expected)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel vm = new(catalog, () => ShellTextResources.For(ShellTextResources.LanguageFromPreference(language)));
        await vm.LoadCommand.ExecuteAsync(null);
        catalog.NextSaveFailure = NvtFwCombiner.Application.UserScripts.UserScriptStoreFailure.UnsafePath;

        await vm.ImportAsync("added.py", "import.py");

        Assert.Equal(expected, vm.Notice);
        Assert.True(vm.HasError);
        Assert.DoesNotContain(vm.Rows, row => row.Name == "added.py");
    }

}
