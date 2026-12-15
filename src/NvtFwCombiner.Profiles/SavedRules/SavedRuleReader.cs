using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.SavedRules;

internal static class SavedRuleReader
{
    internal static SavedRuleResult<SavedRuleDocument> Read(string text, SavedRuleScope scope)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Enum.IsDefined(scope))
        {
            return new SavedRuleResult<SavedRuleDocument>(null,
                [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidScope, "$", new SourceMark(1, 1), scope)]);
        }

        try
        {
            YamlMapping source = Map(Value(RestrictedYamlReader.Read(text)));
            SavedRuleResult<YamlMapping> upgraded = SavedRuleMigrationRegistry.Current.Upgrade(source, scope);
            if (!upgraded.Succeeded || upgraded.Value is not { } document)
            {
                return new SavedRuleResult<SavedRuleDocument>(null, upgraded.Diagnostics);
            }

            using Stream schemaStream = typeof(SavedRuleReader).Assembly.GetManifestResourceStream(
                "NvtFwCombiner.Profiles.SavedRules.saved-rule-v1.schema.json")
                ?? throw new InvalidOperationException("The embedded Saved Rule schema is missing.");
            using JsonDocument schema = JsonDocument.Parse(schemaStream);
            IcSchemaValidator.Validate(document, schema.RootElement);
            ImmutableArray<SavedRuleStep> pre = Steps(document, "pre", scope);
            ImmutableArray<SavedRuleStep> steps = Steps(document, "steps", scope);
            ImmutableArray<SavedRuleStep> post = Steps(document, "post", scope);
            _ = Value(IcFileIdIndex.RequireUnique(pre.Concat(steps).Concat(post)
                .OfType<SavedRuleStep.BuiltIn>().Where(static step => step.Declaration.Id is not null)
                .Select(static step => new IdDeclaration("step", step.Declaration.Id!, step.Declaration.Mark))));
            _ = Index(Items(document, "inputs"));
            SavedRuleDocument result = new(checked((int)Integer(Required(document, "schema-version"))),
                Text(document, "rule"), Text(document, "ic"), Text(document, "layout"),
                OptionalText(document, "base"), OptionalText(document, "content-hash"), Values(document, "settings"),
                [.. Items(document, "inputs").Select(input => new SavedRuleInput(Text(input, "id"), Text(input, "file")))],
                pre, steps, post)
            {
                SkippedGlobalScripts = [.. Items(document, "skip-global-scripts").Select(item =>
                    new SavedRuleSkippedScript(Text(item, "name"), Text(item, "sha256")))],
            };
            return result.SkippedGlobalScripts.Distinct().Count() != result.SkippedGlobalScripts.Length ||
                (scope != SavedRuleScope.UserRule && !result.SkippedGlobalScripts.IsEmpty)
                ? throw new SavedRuleAdmissionException(new SavedRuleDiagnostic(scope == SavedRuleScope.UserRule
                    ? SavedRuleDiagnosticCode.DuplicateId : SavedRuleDiagnosticCode.ScriptOutsideUserRule,
                    "skip-global-scripts", document.Mark, scope))
                : new SavedRuleResult<SavedRuleDocument>(result, upgraded.Diagnostics);
        }
        catch (SavedRuleAdmissionException error)
        {
            return new SavedRuleResult<SavedRuleDocument>(null, [error.Diagnostic]);
        }
        catch (IcBindingException error)
        {
            return new SavedRuleResult<SavedRuleDocument>(null, [SavedRuleDiagnostic.FromIc(error.Error, scope)]);
        }
    }

    private static ImmutableArray<SavedRuleValue> Values(YamlNode document, string key)
    {
        _ = Index(Items(document, key));
        return [.. Items(document, key).Select(value => new SavedRuleValue(Text(value, "id"), IcRuleBinder.Fact(Required(value, "value"))))];
    }

    private static ImmutableArray<SavedRuleStep> Steps(YamlNode document, string key, SavedRuleScope scope)
    {
        return [.. Items(document, key).Select(node => Step(node, scope))];
    }

    private static SavedRuleStep Step(YamlNode node, SavedRuleScope scope)
    {
        return Text(node, "kind") switch
        {
            "script" when scope == SavedRuleScope.UserRule =>
                new SavedRuleStep.Script(Text(node, "name"), Values(node, "parameters"))
                {
                    Phase = OptionalText(node, "phase"),
                    Sha256 = OptionalText(node, "sha256"),
                    Language = OptionalText(node, "language"),
                    InputSlot = OptionalText(node, "input"),
                    TimeoutSeconds = Optional(node, "timeout") is { } timeout ? checked((int)Integer(timeout)) : 60,
                },
            "script" => throw new SavedRuleAdmissionException(new SavedRuleDiagnostic(
                SavedRuleDiagnosticCode.ScriptOutsideUserRule, Text(node, "name"), node.Mark, scope)),
            _ => new SavedRuleStep.BuiltIn(IcRuleBinder.Step(node)),
        };
    }
}

internal sealed class SavedRuleAdmissionException(SavedRuleDiagnostic diagnostic) : Exception(diagnostic.Code.ToString())
{
    internal SavedRuleDiagnostic Diagnostic { get; } = diagnostic;
}
