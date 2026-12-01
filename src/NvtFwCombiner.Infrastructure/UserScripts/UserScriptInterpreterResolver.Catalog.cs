// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed partial class UserScriptInterpreterResolver
{
    // Probe execution remains injected from the existing process owner. This resolver
    // only admits its own resolved candidates and projects path-free descriptors.
    internal async ValueTask<ImmutableArray<UserScriptInterpreter>> ReadKnownAsync(
        Func<ResolvedUserScriptInterpreter, CancellationToken, ValueTask<string?>> readVersion,
        CancellationToken cancellationToken)
    {
        ImmutableArray<UserScriptInterpreter>.Builder known = ImmutableArray.CreateBuilder<UserScriptInterpreter>();
        UserScriptLanguage[] languages = [UserScriptLanguage.Python, UserScriptLanguage.PowerShell];
        foreach (UserScriptLanguage language in languages)
        {
            ResolvedUserScriptInterpreter? resolved = Resolve(language, new UserScriptInterpreterSettings());
            if (resolved is null)
            {
                continue;
            }

            string? text = await readVersion(resolved, cancellationToken).ConfigureAwait(false);
            string? version = text?.Trim();
            if (language == UserScriptLanguage.Python && version is not null && version.StartsWith("Python ", StringComparison.Ordinal))
            {
                version = version[7..];
            }

            if (!Version.TryParse(version, out Version? parsed))
            {
                throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.Unavailable);
            }

            known.Add(new UserScriptInterpreter(
                new UserScriptInterpreterId(language == UserScriptLanguage.Python ? "python-main" : "powershell-main"),
                language, language == UserScriptLanguage.Python ? "Python" : "PowerShell", parsed.ToString()));
        }

        return known.ToImmutable();
    }
}
