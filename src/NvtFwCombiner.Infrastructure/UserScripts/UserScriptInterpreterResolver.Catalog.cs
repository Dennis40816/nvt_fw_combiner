// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptInterpreterResolver
{
    // Probe execution remains injected from the existing process owner. This resolver
    // only admits its own resolved candidates and projects path-free descriptors.
    internal async ValueTask<ImmutableArray<UserScriptInterpreter>> ReadKnownAsync(
        UserScriptInterpreterSettings settings,
        Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> readVersion,
        bool allowMissingConfigured,
        CancellationToken cancellationToken)
    {
        ImmutableArray<UserScriptInterpreter>.Builder known = ImmutableArray.CreateBuilder<UserScriptInterpreter>();
        UserScriptLanguage[] languages = [UserScriptLanguage.Python, UserScriptLanguage.PowerShell];
        foreach (UserScriptLanguage language in languages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool configured = language == UserScriptLanguage.Python ? settings.PythonPath is not null : settings.PowerShellPath is not null;
            ResolvedUserScriptInterpreter? resolved = Resolve(language, settings);
            if (resolved is null)
            {
                if (configured && !allowMissingConfigured)
                {
                    throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.InterpreterNotFound);
                }
                continue;
            }

            string? version;
            try
            {
                version = configured ? await ReadVersionAsync(resolved, readVersion, cancellationToken).ConfigureAwait(false) : null;
            }
            catch (UserScriptUserFolder.StoreException exception)
                when (allowMissingConfigured && exception.Failure == UserScriptStoreFailure.Unavailable)
            {
                // A run treats a broken interpreter as missing; only a selected script that needs it refuses.
                continue;
            }

            known.Add(new UserScriptInterpreter(
                new UserScriptInterpreterId(language == UserScriptLanguage.Python ? "python-main" : "powershell-main"),
                language, language == UserScriptLanguage.Python ? "Python" : "PowerShell", version));
        }

        return known.ToImmutable();
    }

    private static async ValueTask<string> ReadVersionAsync(ResolvedUserScriptInterpreter interpreter,
        Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> readVersion,
        CancellationToken cancellationToken)
    {
        string? text = await readVersion(interpreter, cancellationToken).ConfigureAwait(false);
        string? version = text?.Trim();
        if (interpreter.Language == UserScriptLanguage.Python && version is not null && version.StartsWith("Python ", StringComparison.Ordinal))
        {
            version = version[7..];
        }

        Match match = InterpreterVersion().Match(version ?? string.Empty);
        return match.Success && Version.TryParse(match.Groups["release"].Value, out Version? parsed)
            ? parsed + match.Groups["tag"].Value
            : throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
    }

    // A release number, then the pre-release or local-build tag that preview interpreters print.
    [GeneratedRegex(@"\A(?<release>[0-9]+(?:\.[0-9]+){1,3})(?<tag>(?:-[0-9A-Za-z.\-]{1,32}|(?:a|b|rc)[0-9]{1,4})?\+?)\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex InterpreterVersion();
}
