// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.RuleRun;

// Pure adapter projection shared by execution and editing; no new admission policy.
internal static class SavedRuleScriptProjection
{
    internal static ImmutableArray<UserScriptSequenceStep> ProjectGlobals(UserScriptCatalogSnapshot catalog)
    {
        return [.. catalog.Globals.Select(entry => Project(new SavedRuleStep.Script(entry.Script.Name, [])
        {
            Sha256 = entry.Script.Sha256,
            Language = catalog.Entries.First(item => item.Script == entry.Script).Language == UserScriptLanguage.Python
                ? "python" : "powershell",
            TimeoutSeconds = entry.Timeout is { } timeout ? checked((int)timeout.TotalSeconds) : UserScriptLimits.DefaultTimeoutSeconds,
        }))];
    }

    internal static UserScriptSequenceStep Project(SavedRuleStep.Script script)
    {
        using MemoryStream bytes = new();
        using (Utf8JsonWriter writer = new(bytes))
        {
            writer.WriteStartObject();
            foreach (SavedRuleValue parameter in script.Parameters.OrderBy(static item => item.Id, StringComparer.Ordinal))
            {
                writer.WritePropertyName(parameter.Id);
                if (parameter.Value.Kind == YamlScalarKind.String)
                {
                    writer.WriteStringValue(parameter.Value.Text);
                }
                else
                {
                    writer.WriteRawValue(parameter.Value.Text);
                }
            }
            writer.WriteEndObject();
        }
        using JsonDocument parameters = JsonDocument.Parse(bytes.ToArray());
        UserScriptIdentity identity = new(script.Name,
            script.Sha256 ?? throw new InvalidOperationException("Admitted scripts require a hash."));
        return new UserScriptSequenceStep(identity, script.Language == "python"
            ? UserScriptLanguage.Python : UserScriptLanguage.PowerShell,
            parameters.RootElement, script.TimeoutSeconds, script.InputSlot);
    }
}
