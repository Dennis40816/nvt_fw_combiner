// Copyright (c) 2026. All rights reserved.

using System.Diagnostics;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>Owns the user-script environment policy and its sole process-environment override (ADR 0086).</summary>
internal static class UserScriptEnvironment
{
    internal static Dictionary<string, string> Create(
        UserScriptLanguage language,
        string runDirectory,
        Func<string, string?>? readVariable = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runDirectory);
        Func<string, string?> read = readVariable ?? Environment.GetEnvironmentVariable;
        Dictionary<string, string> environment = new(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        // Interpreters are already resolved to absolute paths. Only Windows loader support is inherited.
        string? systemRoot = read("SystemRoot");
        if (systemRoot is not null)
        {
            environment.Add("SystemRoot", systemRoot);
        }

        // NFC-owned runtime values never inherit host temporary paths or Python settings.
        environment.Add("TEMP", runDirectory);
        environment.Add("TMP", runDirectory);
        switch (language)
        {
            case UserScriptLanguage.Python:
                environment.Add("PYTHONUTF8", "1");
                environment.Add("PYTHONDONTWRITEBYTECODE", "1");
                break;
            case UserScriptLanguage.PowerShell:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported script language.");
        }

        return environment;
    }

    internal static void Apply(ProcessStartInfo startInfo, IReadOnlyDictionary<string, string>? environment)
    {
        if (environment is null)
        {
            return;
        }

        startInfo.Environment.Clear();
        foreach ((string key, string value) in environment)
        {
            startInfo.Environment.Add(key, value);
        }
    }
}
