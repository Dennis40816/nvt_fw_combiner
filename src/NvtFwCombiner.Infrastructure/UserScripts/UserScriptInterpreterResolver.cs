// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>One argument-list interpreter resolution, with discovery injected for hermetic host tests.</summary>
internal sealed partial class UserScriptInterpreterResolver(
    bool windows,
    Func<string, string?> findExecutable,
    bool? supportsStagedFileCustody = null)
{
    internal static UserScriptInterpreterResolver Production { get; } = new(OperatingSystem.IsWindows(), FindExecutable);

    internal bool SupportsStagedFileCustody { get; } = supportsStagedFileCustody ?? windows;

    internal static bool IsConfiguredPathValid(string? path)
    {
        return path is null || Path.IsPathFullyQualified(path);
    }

    internal ResolvedUserScriptInterpreter? Resolve(UserScriptLanguage language, UserScriptInterpreterSettings settings)
    {
        string? configured = language switch
        {
            UserScriptLanguage.Python => settings.PythonPath,
            UserScriptLanguage.PowerShell => settings.PowerShellPath,
            _ => null,
        };
        if (configured is not null)
        {
            string? path = IsConfiguredPathValid(configured) ? findExecutable(configured) : null;
            return path is null ? null : new(path, [], language);
        }

        string? executable = language switch
        {
            UserScriptLanguage.Python => findExecutable(windows ? "py.exe" : "python3"),
            UserScriptLanguage.PowerShell => findExecutable(windows ? "pwsh.exe" : "pwsh") ??
                (windows ? findExecutable("powershell.exe") : null),
            _ => null,
        };
        return executable is null ? null : new(executable,
            windows && language == UserScriptLanguage.Python ? ["-3"] : [], language);
    }

    internal static string? FindExecutable(string name)
    {
        if (Path.IsPathFullyQualified(name))
        {
            return File.Exists(name) ? Path.GetFullPath(name) : null;
        }

        foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            if (Path.IsPathFullyQualified(directory))
            {
                string candidate = Path.Combine(directory, name);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        if (OperatingSystem.IsWindows() && name == "powershell.exe")
        {
            string candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            return File.Exists(candidate) ? candidate : null;
        }

        return null;
    }
}

internal sealed record ResolvedUserScriptInterpreter(
    string ExecutablePath,
    IReadOnlyList<string> PrefixArguments,
    UserScriptLanguage Language)
{
    internal string[] ScriptArguments(string scriptPath)
    {
        return Language switch
        {
            UserScriptLanguage.Python => [.. PrefixArguments, scriptPath, "request.json"],
            UserScriptLanguage.PowerShell => [.. PrefixArguments, "-NoLogo", "-NoProfile", "-NonInteractive", "-File", scriptPath, "request.json"],
            _ => throw new InvalidOperationException("An unsupported interpreter was admitted."),
        };
    }

    internal string[] VersionArguments()
    {
        return Language switch
        {
            UserScriptLanguage.Python => [.. PrefixArguments, "--version"],
            UserScriptLanguage.PowerShell => [.. PrefixArguments, "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "$PSVersionTable.PSVersion.ToString()"],
            _ => throw new InvalidOperationException("An unsupported interpreter was admitted."),
        };
    }
}
