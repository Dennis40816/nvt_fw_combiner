// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptInterpreterResolver
{
    // Probe execution remains injected from the existing process owner. This resolver
    // only admits its own resolved candidates and projects path-free descriptors.
    internal async ValueTask<ImmutableArray<UserScriptInterpreter>> ReadKnownAsync(
        UserScriptInterpreterSettings settings,
        Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> readVersion,
        CancellationToken cancellationToken)
    {
        ImmutableArray<UserScriptInterpreter>.Builder known = ImmutableArray.CreateBuilder<UserScriptInterpreter>();
        UserScriptLanguage[] languages = [UserScriptLanguage.Python, UserScriptLanguage.PowerShell];
        foreach (UserScriptLanguage language in languages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ResolvedUserScriptInterpreter? resolved = Resolve(language, settings);
            if (resolved is null)
            {
                continue;
            }

            bool configured = language == UserScriptLanguage.Python ? settings.PythonPath is not null : settings.PowerShellPath is not null;
            string? version = configured ? await ReadVersionAsync(resolved, readVersion, cancellationToken).ConfigureAwait(false) : null;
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

        return Version.TryParse(version, out Version? parsed) ? parsed.ToString()
            : throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
    }
}
