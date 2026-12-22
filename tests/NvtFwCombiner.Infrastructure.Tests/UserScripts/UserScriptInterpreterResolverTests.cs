// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Checks interpreter selection with injected discovery rather than installed runtimes.</summary>
public sealed class UserScriptInterpreterResolverTests
{
    /// <summary>Default discovery uses only the supported platform-specific interpreter and launcher arguments.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python, true, "py.exe", true)]
    [InlineData(UserScriptLanguage.Python, false, "python3", false)]
    [InlineData(UserScriptLanguage.PowerShell, true, "pwsh.exe", false)]
    [InlineData(UserScriptLanguage.PowerShell, false, "pwsh", false)]
    public void DefaultInterpreterUsesArgumentList(UserScriptLanguage language, bool windows, string expectedName, bool launcher)
    {
        List<string> searched = [];
        UserScriptInterpreterResolver resolver = new(windows, name =>
        {
            searched.Add(name);
            return name;
        });

        ResolvedUserScriptInterpreter resolved = Assert.IsType<ResolvedUserScriptInterpreter>(resolver.Resolve(language, new()));

        Assert.Equal([expectedName], searched);
        Assert.Equal(expectedName, resolved.ExecutablePath);
        string[] expectedPrefix = launcher ? ["-3"] : [];
        Assert.Equal(expectedPrefix, resolved.PrefixArguments);
    }

    /// <summary>Windows falls back to Windows PowerShell only when pwsh is absent.</summary>
    [Fact]
    public void WindowsPowerShellFallbackIsExplicit()
    {
        UserScriptInterpreterResolver resolver = new(true, name => name == "powershell.exe" ? name : null);

        ResolvedUserScriptInterpreter resolved = Assert.IsType<ResolvedUserScriptInterpreter>(
            resolver.Resolve(UserScriptLanguage.PowerShell, new()));

        Assert.Equal("powershell.exe", resolved.ExecutablePath);
        Assert.Equal(["-NoLogo", "-NoProfile", "-NonInteractive", "-File", "example.ps1", "request.json"],
            resolved.ScriptArguments("example.ps1"));
    }

    /// <summary>Configured executable paths containing spaces remain one executable value with no launcher prefix.</summary>
    [Fact]
    public void ConfiguredPythonPathIsNotAShellCommand()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-user-script");
        string configured = Path.Combine(workspace.Root, "interpreter with spaces", "python");
        UserScriptInterpreterResolver resolver = new(true, name => name);

        ResolvedUserScriptInterpreter resolved = Assert.IsType<ResolvedUserScriptInterpreter>(
            resolver.Resolve(UserScriptLanguage.Python, new(PythonPath: configured)));

        Assert.Equal(configured, resolved.ExecutablePath);
        Assert.Equal(["script with spaces.py", "request.json"], resolved.ScriptArguments("script with spaces.py"));
    }

    /// <summary>A relative settings value is neither a PATH search nor a command string.</summary>
    [Fact]
    public void RelativeConfiguredInterpreterFailsClosed()
    {
        UserScriptInterpreterResolver resolver = new(true, _ => throw new InvalidOperationException("Must not search."));

        ResolvedUserScriptInterpreter? resolved = resolver.Resolve(UserScriptLanguage.Python, new(PythonPath: "py -3"));

        Assert.Null(resolved);
    }
}
