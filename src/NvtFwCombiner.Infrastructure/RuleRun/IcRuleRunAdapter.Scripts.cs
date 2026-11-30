// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public Guid CreateRunNonce()
    {
        return createRunNonce is null ? Guid.NewGuid() : createRunNonce();
    }

    private static string? ValidateScripts(SavedRuleDocument document)
    {
        if (document.SkippedGlobalScripts.Distinct().Count() != document.SkippedGlobalScripts.Length)
        {
            return "rule.script.skip-duplicate";
        }
        foreach ((SavedRuleStep.Script script, string phase) in ScriptSteps(document))
        {
            if (!UserScriptIdentity.IsValidName(script.Name) || !UserScriptIdentity.IsValidSha256(script.Sha256))
            {
                return "rule.script.identity-required";
            }
            string? extension = script.Language switch
            {
                "python" => ".py",
                "powershell" => ".ps1",
                _ => null,
            };
            if (extension is null || !script.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(script.Name, "nfc_script.py", StringComparison.OrdinalIgnoreCase))
            {
                return "rule.script.language-invalid";
            }
            if (phase == "pre" ? !document.Inputs.Any(input => input.Id == script.InputSlot) : script.InputSlot is not null)
            {
                return "rule.script.input-invalid";
            }
        }
        return null;
    }

    private static (SavedRuleStep.Script Script, string Phase)[] ScriptSteps(SavedRuleDocument document)
    {
        List<(SavedRuleStep.Script Script, string Phase)> result = [];
        foreach (SavedRuleStep.Script script in document.Pre.OfType<SavedRuleStep.Script>())
        {
            result.Add((script, script.Phase ?? "pre"));
        }
        int remainingMappings = document.Steps.OfType<SavedRuleStep.BuiltIn>().Count();
        foreach (SavedRuleStep step in document.Steps)
        {
            if (step is SavedRuleStep.Script script)
            {
                result.Add((script, script.Phase ?? (remainingMappings > 0 ? "pre" : "post")));
            }
            else
            {
                remainingMappings--;
            }
        }
        foreach (SavedRuleStep.Script script in document.Post.OfType<SavedRuleStep.Script>())
        {
            result.Add((script, script.Phase ?? "post"));
        }
        return [.. result];
    }

    private RuleRunScripts ScriptDeclarations(SavedRuleDocument document)
    {
        (SavedRuleStep.Script Script, string Phase)[] steps = ScriptSteps(document);
        return new([.. steps.Where(static item => item.Phase == "pre").Select(static item => SequenceStep(item.Script))],
            [.. steps.Where(static item => item.Phase == "post").Select(static item => SequenceStep(item.Script))],
            globalScripts.IsDefault ? [] : globalScripts,
            [.. document.SkippedGlobalScripts.Select(static item => new UserScriptIdentity(item.Name, item.Sha256))]);
    }

    private static UserScriptSequenceStep SequenceStep(SavedRuleStep.Script script)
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
        return new(new UserScriptIdentity(script.Name, script.Sha256!), script.Language == "python"
            ? UserScriptLanguage.Python : UserScriptLanguage.PowerShell, parameters.RootElement, script.TimeoutSeconds, script.InputSlot);
    }

    public UserScriptRequest CreateScriptRequest(RuleRunHandle handle, CompositionPlan plan,
        UserScriptSequenceInvocation invocation, ImmutableDictionary<string, RuleRunSnapshot> inputs, string runId)
    {
        if (handle is not IcRunHandle { Saved: { } saved } authority)
        {
            throw new ArgumentException("Only a bound user rule can build a script request.", nameof(handle));
        }
        string space = invocation.Phase == UserScriptPhase.Pre ? invocation.Step.InputSlot! : plan.OutputSpaceId;
        long length = invocation.WorkBytes.Length;
        UserScriptRegion[] regions = [.. authority.Selection.Layout.Regions.Values
            .Where(region => region.Origin == "map" && region.Space == space && region.Range.Start < length)
            .OrderBy(static region => region.Id, StringComparer.Ordinal)
            .Select(region => new UserScriptRegion(region.Id, WorkRange(region.Range, length), ScriptAccess(region.Access)))];
        // The allowance is projected from the compiled operation geometry. It is
        // never expanded to include bytes just because a script changed them.
        ByteRange[] declared = invocation.Phase == UserScriptPhase.Pre
            ? [.. plan.OrderedOperations.Where(operation => operation.SourceSpaceId == space && operation.SourceRange is not null)
                .Select(static operation => operation.SourceRange!.Value)
                .Concat(plan.Initializations.Where(initial => initial.ReferenceSpaceId == space)
                    .Select(static initial => new ByteRange(0, initial.Capacity)))]
            : [.. plan.OrderedOperations.Where(operation => operation.TargetSpaceId == space)
                .SelectMany(static operation => operation.DeclaredWriteRanges)];
        UserScriptRange[] writable = [.. declared.Where(range => range.Start < length)
            .Select(range => WorkRange(range, length)).Distinct()];
        return new UserScriptRequest(runId + "-" + invocation.StepNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
            saved.IcId, new UserScriptRule(saved.RuleId, Path.GetFileName(authority.SourcePath!)),
            invocation.StepNumber, invocation.Phase, invocation.Step.Parameters, invocation.Step.Script, invocation.Step.Language,
            invocation.ScriptBytes, invocation.WorkBytes, regions,
            ScriptFields(authority.Selection.Layout, space, invocation.WorkBytes),
            inputs.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => new UserScriptInput(pair.Key, pair.Value.Bytes.ToArray())),
            writable, invocation.Step.TimeoutSeconds, invocation.AllowedScriptHashes);
    }

    private static UserScriptRange WorkRange(ByteRange range, long length)
    {
        return new("work", range.Start, Math.Min(range.EndExclusive, length));
    }

    private static UserScriptRegionAccess ScriptAccess(string? access)
    {
        return access switch
        {
            "hidden" => UserScriptRegionAccess.Hidden,
            "read-only" => UserScriptRegionAccess.ReadOnly,
            "whole" or "parts" or "explicit" => UserScriptRegionAccess.Write,
            _ => throw new ArgumentException("Unknown script region access.", nameof(access)),
        };
    }
}
