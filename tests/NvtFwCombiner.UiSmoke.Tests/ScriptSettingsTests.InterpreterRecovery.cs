using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>Each Browse button updates only its own draft and leaves it intact on cancellation.</summary>
    [AvaloniaFact]
    public async Task InterpreterBrowsePicksAndCancelsForBothExecutables()
    {
        using TempWorkspace workspace = TempWorkspace.Create("interpreter-browse");
        RecordingInterpreterSettings settings = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, new RecordingCatalog(), interpreterSettings: settings);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        ScriptSettingsViewModel scripts = host.Shell.Settings.Scripts!;
        await scripts.InterpreterEditor.LoadCommand.ExecutionTask!;
        await scripts.LoadCommand.ExecutionTask!;
        host.Render();
        ScriptInterpretersPage page = InterpreterPage(host);
        TextBox python = page.FindControl<TextBox>("PythonInterpreter")!;
        TextBox powerShell = page.FindControl<TextBox>("PowerShellInterpreter")!;
        string pythonPath = workspace.PathFor("python.exe");
        string powerShellPath = workspace.PathFor("pwsh.exe");
        using IStorageFile pythonFile = FirmwareBrowseProcessSmokeTests.CreateStorageItem<IStorageFile>(new Uri(pythonPath));
        using IStorageFile powerShellFile = FirmwareBrowseProcessSmokeTests.CreateStorageItem<IStorageFile>(new Uri(powerShellPath));

        Browse("PythonBrowseAction", [pythonFile]);
        Assert.Equal(pythonPath, python.Text);
        Assert.True(string.IsNullOrEmpty(powerShell.Text));
        Browse("PythonBrowseAction", []);
        Assert.Equal(pythonPath, python.Text);
        Browse("PowerShellBrowseAction", [powerShellFile]);
        Assert.Equal(powerShellPath, powerShell.Text);
        Browse("PowerShellBrowseAction", []);
        Assert.Equal(powerShellPath, powerShell.Text);
        Assert.Equal(pythonPath, python.Text);
        Assert.False(scripts.InterpreterEditor.HasError);
        Assert.Empty(settings.Saves);

        void Browse(string buttonName, IReadOnlyList<IStorageFile> files)
        {
            FirmwareBrowseProcessSmokeTests.StorageProviderProxy provider =
                FirmwareBrowseProcessSmokeTests.SetFilePicker(host.Window, files);
            Assert.True(page.FindControl<Button>(buttonName)!.Focus());
            host.Press(PhysicalKey.Enter);
            FilePickerOpenOptions options = Assert.IsType<FilePickerOpenOptions>(provider.OpenOptions);
            Assert.False(options.AllowMultiple);
            Assert.Equal(["*.exe"], Assert.Single(options.FileTypeFilter!).Patterns);
        }
    }

    /// <summary>A refused first catalog still allows independent settings edits and returns only after Ready.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task InterpreterRecoveryRemainsEditableUntilCatalogReady(bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("interpreter-recovery");
        RecordingCatalog catalog = new() { NextReadFailure = UserScriptStoreFailure.InterpreterNotFound };
        UserScriptCatalogSnapshot before = await SnapshotAsync(catalog.Inner);
        RecordingInterpreterSettings settings = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, dark: dark,
            chinese: chinese, interpreterSettings: settings);
        ScriptSettingsViewModel scripts = await SelectScriptsAsync(host);
        Assert.Empty(scripts.Rows);
        Assert.False(scripts.CanAdd);
        Assert.Equal(scripts.Text.Failure(UserScriptStoreFailure.InterpreterNotFound), scripts.Notice);
        Button open = Page(host).FindControl<Button>("OpenInterpretersAction")!;
        Assert.True(open.IsEffectivelyVisible);
        Assert.Contains("primary", open.Classes);
        Assert.DoesNotContain("primary", Page(host).FindControl<Button>("AddScriptAction")!.Classes);
        Assert.Same(open, Assert.Single(Page(host).GetVisualDescendants().OfType<Button>(),
            button => button.IsEffectivelyVisible && button.Classes.Contains("primary")));
        CaptureRecovery(host, "scripts-unavailable", dark, chinese);

        catalog.NextReadFailure = UserScriptStoreFailure.InterpreterNotFound;
        Assert.True(open.Focus());
        Press(Key.Enter, PhysicalKey.Enter);
        ScriptInterpretersViewModel editor = scripts.InterpreterEditor;
        await editor.LoadCommand.ExecutionTask!;
        host.Render();
        Assert.True(editor.CanEdit);
        Assert.Equal(7, editor.Revision);
        ScriptInterpretersPage page = InterpreterPage(host);
        TextBox python = page.FindControl<TextBox>("PythonInterpreter")!;
        TextBox powershell = page.FindControl<TextBox>("PowerShellInterpreter")!;
        Button clear = page.FindControl<Button>("PythonClearAction")!;
        Button clearPowerShell = page.FindControl<Button>("PowerShellClearAction")!;
        Assert.Same(page.FindControl<Button>("SaveInterpretersAction"),
            Assert.Single(page.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && button.Classes.Contains("primary")));
        Assert.Equal(settings.Settings.PythonPath, python.Text);
        Assert.Equal(editor.Text.Automatic, powershell.PlaceholderText);
        Assert.True(clear.IsEffectivelyEnabled);
        Assert.False(clearPowerShell.IsEffectivelyEnabled);
        CaptureRecovery(host, "interpreters-recovery", dark, chinese);
        Assert.True(python.Focus());
        Press(Key.Tab, PhysicalKey.Tab);
        Assert.Same(page.FindControl<Button>("PythonBrowseAction"), host.Window.FocusManager.GetFocusedElement());
        Press(Key.Tab, PhysicalKey.Tab);
        Assert.Same(clear, host.Window.FocusManager.GetFocusedElement());
        foreach (Button icon in page.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("inlineEdit")))
        {
            Assert.Equal(32, icon.Bounds.Width);
            Assert.Equal(32, icon.Bounds.Height);
            Assert.NotNull(ToolTip.GetTip(icon));
        }
        Press(Key.Enter, PhysicalKey.Enter);
        Assert.True(string.IsNullOrEmpty(python.Text));
        Assert.False(clear.IsEffectivelyEnabled);
        Assert.True(powershell.Focus());
        host.Window.KeyTextInput(@"C:\example\PowerShell\pwsh.exe");
        host.Render();
        Assert.True(clearPowerShell.IsEffectivelyEnabled);
        catalog.NextReadFailure = UserScriptStoreFailure.InterpreterNotFound;
        Assert.True(page.FindControl<Button>("SaveInterpretersAction")!.Focus());
        Press(Key.Enter, PhysicalKey.Enter);
        await editor.SaveCommand.ExecutionTask!;
        host.Render();
        UserScriptInterpreterSettingsEdit edit = Assert.Single(settings.Saves);
        Assert.Null(edit.Settings.PythonPath);
        Assert.Equal(powershell.Text, edit.Settings.PowerShellPath);
        Assert.Equal(7, edit.Revision);
        Assert.True(host.Shell.Settings.IsInterpretersSelected);
        Assert.True(editor.CanEdit);
        Assert.True(editor.HasError);
        Assert.Equal(editor.Text.Failure(UserScriptStoreFailure.InterpreterNotFound), editor.Notice);
        Assert.Empty(scripts.Rows);

        Assert.True(python.Focus());
        host.Window.KeyTextInput(@"C:\example\Python-new\python.exe");
        host.Render();
        Assert.True(clear.IsEffectivelyEnabled);
        Assert.True(clearPowerShell.Focus());
        Press(Key.Enter, PhysicalKey.Enter);
        Assert.True(string.IsNullOrEmpty(powershell.Text));
        Assert.False(clearPowerShell.IsEffectivelyEnabled);
        Assert.True(page.FindControl<Button>("SaveInterpretersAction")!.Focus());
        Press(Key.Enter, PhysicalKey.Enter);
        await editor.SaveCommand.ExecutionTask!;
        host.Render();
        Assert.True(host.Shell.Settings.IsScriptsSelected);
        Assert.False(scripts.NeedsReload);
        Assert.Equal(2, scripts.Rows.Count);
        Assert.Equal(8, settings.Saves[1].Revision);
        Assert.Equal(python.Text, settings.Saves[1].Settings.PythonPath);
        Assert.Null(settings.Saves[1].Settings.PowerShellPath);
        Assert.Empty(catalog.Saves);
        UserScriptCatalogSnapshot after = await SnapshotAsync(catalog.Inner);
        Assert.All(after.Entries, entry => Assert.False(entry.Approved));
        Assert.Same(before.LastRun, after.LastRun);
        Assert.False(scripts.HasNotice);
        Assert.Equal(0, catalog.LibraryRemovals);

        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        await editor.LoadCommand.ExecutionTask!;
        editor.PythonPath = @"C:\unsaved\python.exe";
        host.Render();
        Button cancel = Assert.Single(InterpreterPage(host).GetVisualDescendants().OfType<Button>(),
            button => button.Command == editor.CancelCommand);
        Assert.True(cancel.Focus());
        Press(Key.Enter, PhysicalKey.Enter);
        Assert.True(host.Shell.Settings.IsScriptsSelected);
        Assert.Equal(2, settings.Saves.Count);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        await editor.LoadCommand.ExecutionTask!;
        Assert.Equal(settings.Settings.PythonPath, editor.PythonPath);

        void Press(Key key, PhysicalKey physical)
        {
            host.Window.KeyPress(key, RawInputModifiers.None, physical, null);
            host.Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            host.Render();
        }
    }

    /// <summary>A typed path survives leaving the section; without an unsaved edit, re-entry reads the saved paths again.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterpreterDraftSurvivesLeavingAndReenteringTheSection(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("interpreter-draft");
        RecordingInterpreterSettings settings = new() { FailRead = true };
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, new RecordingCatalog(), dark: dark,
            interpreterSettings: settings);
        ScriptInterpretersViewModel editor = host.Shell.Settings.Scripts!.InterpreterEditor;
        await EnterAsync();
        Assert.False(editor.CanEdit);

        settings.FailRead = false;
        await EnterAsync();
        Assert.Equal(settings.Settings.PythonPath, editor.PythonPath);

        settings.Settings = new(@"C:\example\Python-saved\python.exe");
        await EnterAsync();
        Assert.Equal(settings.Settings.PythonPath, editor.PythonPath);

        TextBox python = InterpreterPage(host).FindControl<TextBox>("PythonInterpreter")!;
        TextBox powerShell = InterpreterPage(host).FindControl<TextBox>("PowerShellInterpreter")!;
        python.Text = @"C:\example\Python-typed\python.exe";
        powerShell.Text = @"C:\example\PowerShell-typed\pwsh.exe";
        await EnterAsync();
        CaptureRecovery(host, "interpreters-draft-reentry", dark, chinese: false);
        Assert.Equal(@"C:\example\Python-typed\python.exe", python.Text);
        Assert.Equal(@"C:\example\PowerShell-typed\pwsh.exe", powerShell.Text);
        Assert.Empty(settings.Saves);

        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(new UserScriptInterpreterSettings(python.Text, powerShell.Text), settings.Settings);
        settings.Settings = new(@"C:\example\Python-latest\python.exe");
        await EnterAsync();
        Assert.Equal(settings.Settings.PythonPath, editor.PythonPath);
        Assert.Equal(string.Empty, editor.PowerShellPath);

        async Task EnterAsync()
        {
            host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Preferences);
            host.Render();
            host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
            await editor.LoadCommand.ExecutionTask!;
            await host.Shell.Settings.Scripts!.LoadCommand.ExecutionTask!;
            host.Render();
        }
    }

    /// <summary>Settings refusals keep both drafts, never reload the catalog, and recover on an explicit Save.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterpreterSaveFailureRetainsDraftWithoutCatalogFallback(bool throws)
    {
        RecordingCatalog catalog = new();
        RecordingInterpreterSettings settings = new();
        ShellLanguage language = ShellLanguage.English;
        ScriptInterpretersViewModel editor = new(settings, new ScriptSettingsViewModel(catalog, () => ShellTextResources.For(language)),
            () => ShellTextResources.For(language), () => { });
        await editor.LoadCommand.ExecuteAsync(null);
        editor.PythonPath = @"C:\missing\python.exe";
        editor.PowerShellPath = @"C:\missing\pwsh.exe";
        settings.FailSave = true;
        settings.ThrowOnSave = throws;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(@"C:\missing\python.exe", editor.PythonPath);
        Assert.Equal(@"C:\missing\pwsh.exe", editor.PowerShellPath);
        Assert.True(editor.CanEdit);
        Assert.Equal(7, editor.Revision);
        Assert.Equal(0, catalog.Reads);
        Assert.Equal(editor.Text.Failure(UserScriptStoreFailure.Unavailable), editor.Notice);
        language = ShellLanguage.ChineseTraditional;
        editor.RefreshText();
        Assert.Equal("指令碼儲存空間無法使用。\n請檢查指令碼儲存資料夾的存取權限。", editor.Notice);
        settings.FailSave = false;
        catalog.NextReadFailure = UserScriptStoreFailure.InterpreterNotFound;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(@"C:\missing\python.exe", settings.Saves[1].Settings.PythonPath);
        Assert.Equal(@"C:\missing\pwsh.exe", settings.Saves[1].Settings.PowerShellPath);
        Assert.Equal(1, catalog.Reads);
        Assert.True(editor.CanEdit);
        Assert.Equal("所需的解譯器無法使用。\n請開啟「解譯器」並選擇已安裝的解譯器。", editor.Notice);
    }

    /// <summary>Stale settings discard both drafts and reload once; refusal keeps Save locked until a fresh read.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleInterpreterRevisionReloadsWithoutResending(bool readFails)
    {
        RecordingCatalog catalog = new();
        ScriptSettingsViewModel scripts = Model(catalog);
        RecordingInterpreterSettings settings = new();
        bool returned = false;
        ScriptInterpretersViewModel editor = new(settings, scripts,
            () => ShellTextResources.For(ShellLanguage.English), () => returned = true);
        await editor.LoadCommand.ExecuteAsync(null);
        editor.PythonPath = @"C:\draft\python.exe";
        editor.PowerShellPath = @"C:\draft\pwsh.exe";
        settings.Settings = new(@"C:\latest\python.exe");
        settings.Revision++;
        settings.FailRead = readFails;
        await editor.SaveCommand.ExecuteAsync(null);
        _ = Assert.Single(settings.Saves);
        Assert.Equal(2, settings.Reads);
        Assert.False(returned);
        Assert.Equal(0, catalog.Reads);
        if (readFails)
        {
            Assert.Null(editor.Revision);
            Assert.False(editor.CanEdit);
            await editor.SaveCommand.ExecuteAsync(null);
            _ = Assert.Single(settings.Saves);
            settings.FailRead = false;
            await editor.LoadCommand.ExecuteAsync(null);
        }
        else
        {
            Assert.Equal(editor.Text.InterpreterSettingsReloaded, editor.Notice);
        }
        Assert.Equal(settings.Settings.PythonPath, editor.PythonPath);
        Assert.Equal(string.Empty, editor.PowerShellPath);
        Assert.Equal(settings.Revision, editor.Revision);
        Assert.True(editor.CanEdit);
    }

    /// <summary>A revision moved by another script change keeps the draft and saves it, because the saved paths did not change.</summary>
    [AvaloniaFact]
    public async Task StaleInterpreterRevisionWithUnchangedPathsSavesTheDraft()
    {
        ScriptSettingsViewModel scripts = Model(new RecordingCatalog());
        RecordingInterpreterSettings settings = new();
        bool returned = false;
        ScriptInterpretersViewModel editor = new(settings, scripts,
            () => ShellTextResources.For(ShellLanguage.English), () => returned = true);
        await editor.LoadCommand.ExecuteAsync(null);
        editor.PythonPath = "typed-python";
        editor.PowerShellPath = "typed-pwsh";
        settings.Revision++;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(new UserScriptInterpreterSettings("typed-python", "typed-pwsh"), settings.Settings);
        Assert.Equal(2, settings.Saves.Count);
        Assert.True(returned);
    }

    /// <summary>A delayed settings write retains its draft and blocks duplicate Save and Cancel until reload completes.</summary>
    [AvaloniaFact]
    public async Task InterpreterSaveWaitsForReceiptAndCatalogBeforeReturning()
    {
        RecordingCatalog catalog = new() { ReadGate = new() };
        RecordingInterpreterSettings settings = new() { SaveGate = new() };
        bool returned = false;
        ScriptInterpretersViewModel editor = new(settings, Model(catalog),
            () => ShellTextResources.For(ShellLanguage.English), () => returned = true);
        await editor.LoadCommand.ExecuteAsync(null);
        editor.PythonPath = @"C:\example\new.exe";
        Task save = editor.SaveCommand.ExecuteAsync(null);
        try
        {
            Assert.True(editor.IsBusy);
            Assert.False(editor.CanEdit);
            Assert.False(editor.CancelCommand.CanExecute(null));
            Assert.Equal(0, catalog.Reads);
            Assert.Equal(7, editor.Revision);
            settings.SaveGate.SetResult();
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { });
            Assert.False(returned);
        }
        finally
        {
            _ = settings.SaveGate.TrySetResult();
            catalog.ReadGate.SetResult();
            await save;
        }
        Assert.True(returned);
        Assert.False(editor.IsBusy);
        _ = Assert.Single(settings.Saves);
    }

    /// <summary>Save waits for the read that is really running, also after the page asked for the catalog again.</summary>
    [AvaloniaFact]
    public async Task InterpreterSaveWaitsForTheRunningReadAfterARepeatedLoadRequest()
    {
        RecordingCatalog catalog = new() { ReadGate = new() };
        RecordingInterpreterSettings settings = new();
        ScriptSettingsViewModel scripts = Model(catalog);
        bool returned = false;
        ScriptInterpretersViewModel editor = new(settings, scripts,
            () => ShellTextResources.For(ShellLanguage.English), () => returned = true);
        Task first = scripts.LoadCommand.ExecuteAsync(null);
        await scripts.LoadCommand.ExecuteAsync(null);
        await editor.LoadCommand.ExecuteAsync(null);
        editor.PythonPath = @"C:\example\new.exe";
        Task save = editor.SaveCommand.ExecuteAsync(null);
        try
        {
            Assert.False(save.IsCompleted);
            Assert.False(returned);
        }
        finally
        {
            catalog.ReadGate.SetResult();
            await first;
            await save;
        }
        Assert.True(returned);
        Assert.Equal(2, catalog.Reads);
        Assert.False(scripts.NeedsReload);
    }

    /// <summary>A late save applies its receipt and catalog without leaving the user's current section.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterpreterSaveDoesNotNavigateAfterLeavingPage(bool leaveDuringCatalogReload)
    {
        using TempWorkspace workspace = TempWorkspace.Create("interpreter-save-navigation");
        RecordingCatalog catalog = new();
        RecordingInterpreterSettings settings = new() { SaveGate = new() };
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, interpreterSettings: settings);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        ScriptSettingsViewModel scripts = host.Shell.Settings.Scripts!;
        ScriptInterpretersViewModel editor = scripts.InterpreterEditor;
        await editor.LoadCommand.ExecutionTask!;
        await scripts.LoadCommand.ExecutionTask!;
        int reads = catalog.Reads;
        editor.PythonPath = @"C:\example\new.exe";
        editor.PowerShellPath = @"C:\example\pwsh.exe";
        catalog.ReadGate = new();
        Task save = editor.SaveCommand.ExecuteAsync(null);
        try
        {
            Assert.True(editor.IsBusy);
            Assert.True(host.Shell.Settings.IsInterpretersSelected);
            if (leaveDuringCatalogReload)
            {
                settings.SaveGate.SetResult();
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { });
                Assert.Equal(reads + 1, catalog.Reads);
                Assert.True(editor.IsBusy);
            }
            host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Preferences);
            Assert.True(host.Shell.Settings.IsPreferencesSelected);
        }
        finally
        {
            _ = settings.SaveGate.TrySetResult();
            catalog.ReadGate.SetResult();
            await save;
        }
        Assert.True(host.Shell.Settings.IsPreferencesSelected);
        UserScriptInterpreterSettingsEdit edit = Assert.Single(settings.Saves);
        Assert.Equal(new UserScriptInterpreterSettings(editor.PythonPath, editor.PowerShellPath), edit.Settings);
        Assert.Equal(edit.Settings, settings.Settings);
        Assert.Equal(settings.Revision, editor.Revision);
        Assert.Equal(reads + 1, catalog.Reads);
        Assert.False(scripts.NeedsReload);
        Assert.Equal((await SnapshotAsync(catalog.Inner)).Globals, scripts.Rows.Select(row => row.Entry));
        Assert.False(editor.IsBusy);
    }

    private static ScriptInterpretersPage InterpreterPage(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<ScriptInterpretersPage>(), page => page.IsEffectivelyVisible);
    }

    private static void CaptureRecovery(MergeOutputLayoutTestHost host, string name, bool dark, bool chinese)
    {
        if (Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR") is { Length: > 0 })
        {
            host.Capture($"{name}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        }
    }

    private sealed class RecordingInterpreterSettings : IUserScriptInterpreterSettingsRepository
    {
        internal UserScriptInterpreterSettings Settings { get; set; } = new(@"C:\example\Python\python.exe");
        internal long Revision { get; set; } = 7;
        internal int Reads { get; private set; }
        internal bool FailRead { get; set; }
        internal UserScriptInterpreterSettingsResult.Refused? Refusal { get; set; }
        internal bool FailSave { get; set; }
        internal bool ThrowOnSave { get; set; }
        internal TaskCompletionSource? SaveGate { get; set; }
        internal List<UserScriptInterpreterSettingsEdit> Saves { get; } = [];

        public ValueTask<UserScriptInterpreterSettingsResult> ReadInterpreterSettingsAsync(CancellationToken cancellationToken)
        {
            Reads++;
            return ValueTask.FromResult((UserScriptInterpreterSettingsResult?)Refusal ?? (FailRead
                ? new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable)
                : new UserScriptInterpreterSettingsResult.Ready(Settings, Revision)));
        }

        public async ValueTask<UserScriptInterpreterSettingsResult> SaveInterpreterSettingsAsync(
            UserScriptInterpreterSettingsEdit edit, CancellationToken cancellationToken)
        {
            Saves.Add(edit);
            if (Refusal is { } refusal) { return refusal; }
            if (FailSave)
            {
                return ThrowOnSave ? throw new IOException("Synthetic settings save failure.")
                    : new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable);
            }
            if (SaveGate is { } gate)
            {
                await gate.Task.WaitAsync(cancellationToken);
            }
            if (edit.Revision != Revision)
            {
                return new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.StaleRevision);
            }
            Settings = edit.Settings;
            return new UserScriptInterpreterSettingsResult.Ready(Settings, ++Revision);
        }
    }
}
