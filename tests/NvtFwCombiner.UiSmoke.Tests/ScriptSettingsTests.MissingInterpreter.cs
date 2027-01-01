using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Nvt.Core.Processes;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>A saved missing path reports the real catalog failure and remains editable through recovery.</summary>
    [AvaloniaTheory]
    [InlineData(UserScriptLanguage.Python)]
    [InlineData(UserScriptLanguage.PowerShell)]
    public async Task MissingConfiguredInterpreterKeepsRecoveryAvailable(UserScriptLanguage language)
    {
        using TempWorkspace workspace = TempWorkspace.Create("missing-interpreter");
        UserScriptCatalog catalog = CreateRealCatalog(workspace);
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, interpreterSettings: catalog);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        ScriptSettingsViewModel scripts = host.Shell.Settings.Scripts!;
        ScriptInterpretersViewModel editor = scripts.InterpreterEditor;
        await editor.LoadCommand.ExecutionTask!;
        await scripts.LoadCommand.ExecutionTask!;
        string missing = workspace.PathFor(language == UserScriptLanguage.Python ? "missing/python.exe" : "missing/pwsh.exe");
        Assert.False(File.Exists(missing));
        if (language == UserScriptLanguage.Python) { editor.PythonPath = missing; }
        else { editor.PowerShellPath = missing; }
        host.Render();
        Button save = InterpreterPage(host).FindControl<Button>("SaveInterpretersAction")!;
        Assert.True(save.Focus());
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        await editor.SaveCommand.ExecutionTask!;
        host.Render();

        UserScriptInterpreterSettingsResult.Ready saved = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new UserScriptInterpreterSettings(
            language == UserScriptLanguage.Python ? missing : null,
            language == UserScriptLanguage.PowerShell ? missing : null), saved.Settings);
        Assert.True(host.Shell.Settings.IsInterpretersSelected);
        Assert.True(editor.CanEdit);
        Assert.True(editor.HasError);
        Assert.Equal(editor.Text.Failure(UserScriptStoreFailure.InterpreterNotFound), editor.Notice);
        Assert.Contains(InterpreterPage(host).GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == editor.Notice);
        string prefix = language == UserScriptLanguage.Python ? "Python" : "PowerShell";
        Button clear = InterpreterPage(host).FindControl<Button>(prefix + "ClearAction")!;
        Assert.True(clear.IsEffectivelyEnabled);
        Assert.True(InterpreterPage(host).FindControl<Button>(prefix + "BrowseAction")!.IsEffectivelyEnabled);
        Assert.True(save.IsEffectivelyEnabled);

        _ = await SelectScriptsAsync(host);
        Assert.True(scripts.CanRecoverInterpreter);
        Button recover = Page(host).FindControl<Button>("OpenInterpretersAction")!;
        Assert.True(recover.IsEffectivelyVisible);
        Assert.True(recover.IsEffectivelyEnabled);
        Assert.True(recover.Focus());
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        await editor.LoadCommand.ExecutionTask!;
        await scripts.LoadCommand.ExecutionTask!;
        host.Render();
        Assert.True(host.Shell.Settings.IsInterpretersSelected);
        clear = InterpreterPage(host).FindControl<Button>(prefix + "ClearAction")!;
        Assert.True(clear.Focus());
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        await editor.SaveCommand.ExecuteAsync(null);
        host.Render();
        Assert.Equal(new UserScriptInterpreterSettings(), Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken)).Settings);
        Assert.True(host.Shell.Settings.IsScriptsSelected);
        Assert.False(scripts.HasError);
        Assert.False(scripts.CanRecoverInterpreter);
    }

    /// <summary>A script-list change does not make a typed path stale; newer saved paths still do.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterpreterDraftStaysSavableAfterAScriptListChange(bool savedPathsChanged)
    {
        using TempWorkspace workspace = TempWorkspace.Create("interpreter-draft-revision");
        UserScriptCatalog catalog = CreateRealCatalog(workspace);
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, interpreterSettings: catalog);
        ScriptSettingsViewModel scripts = host.Shell.Settings.Scripts!;
        ScriptInterpretersViewModel editor = scripts.InterpreterEditor;
        await EnterInterpretersAsync();
        string typed = workspace.PathFor("typed/python.exe");
        editor.PythonPath = typed;

        _ = await SelectScriptsAsync(host);
        long? before = scripts.Revision;
        string script = workspace.PathFor("sample.py");
        await File.WriteAllTextAsync(script, "print('sample')", TestContext.Current.CancellationToken);
        await scripts.ImportAsync("sample.py", script);
        Assert.NotEqual(before, scripts.Revision);
        string elsewhere = workspace.PathFor("elsewhere/pwsh.exe");
        if (savedPathsChanged)
        {
            _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await catalog.SaveInterpreterSettingsAsync(
                new(new(PowerShellPath: elsewhere), scripts.Revision!.Value), TestContext.Current.CancellationToken));
        }

        await EnterInterpretersAsync();
        Assert.Equal(typed, editor.PythonPath);
        Assert.Equal(string.Empty, editor.PowerShellPath);
        await editor.SaveCommand.ExecuteAsync(null);

        UserScriptInterpreterSettings saved = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken)).Settings;
        if (savedPathsChanged)
        {
            Assert.Equal(new UserScriptInterpreterSettings(PowerShellPath: elsewhere), saved);
            Assert.Equal(string.Empty, editor.PythonPath);
            Assert.Equal(elsewhere, editor.PowerShellPath);
            Assert.Equal(editor.Text.InterpreterSettingsReloaded, editor.Notice);
        }
        else
        {
            Assert.Equal(new UserScriptInterpreterSettings(typed), saved);
            Assert.Equal(typed, editor.PythonPath);
        }

        async Task EnterInterpretersAsync()
        {
            host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
            await (editor.LoadCommand.ExecutionTask ?? Task.CompletedTask);
            await scripts.LoadCommand.ExecutionTask!;
            host.Render();
        }
    }

    private static UserScriptCatalog CreateRealCatalog(TempWorkspace workspace)
    {
        StagedExternalProcessorHost processHost = new(new ExternalCombinerToolRegistry([]),
            AppContext.BaseDirectory, workspace.PathFor("staging"), new SystemExternalProcessRunner(), []);
        return processHost.CreateUserScriptCatalog(workspace.PathFor("user"), TimeProvider.System,
            static (_, _) => ValueTask.FromResult(ImmutableArray<UserScriptRule>.Empty));
    }
}
