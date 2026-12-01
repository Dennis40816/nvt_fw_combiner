// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class SavedRuleStepCodec
{
    private static UserScriptSequenceStep? ProjectScript(SavedRuleStep.Script script)
    {
        // Old, admitted references have no executable identity. Preserve their
        // complete declaration in the handle; never invent a hash or language.
        return UserScriptIdentity.IsValidName(script.Name) && UserScriptIdentity.IsValidSha256(script.Sha256) &&
            script.Language is "python" or "powershell"
            ? SavedRuleScriptProjection.Project(script)
            : null;
    }

    private static SavedRuleStep.Script? ReplaceScript(RuleRunStep row, StepHandle handle,
        SavedRuleStep.Script original, string phase, string path, List<UiPortFieldIssue> issues)
    {
        // An explicit phase overrides placement at run time, so a move that disagrees with it would not take effect.
        bool phaseConflict = original.Phase is not null && phase != handle.Phase && phase != original.Phase;
        string? unsupported = row.Kind != RuleRunStepKind.Script ? ".kind"
            : row.Id != handle.ProjectedId ? ".id" : row.InputRange is not null ? ".from"
            : row.OutputRange is not null ? ".to"
            : phaseConflict ? ".phase" : null;
        if (unsupported is not null)
        {
            issues.Add(Issue(path + unsupported, "saved-rule.step.unsupported-edit"));
            return null;
        }
        if (row.Script is not { } script)
        {
            if (ProjectScript(original) is not null || row.SourceInput != original.InputSlot)
            {
                issues.Add(Issue(path + ".script", "saved-rule.step.unsupported-edit"));
                return null;
            }
            return original;
        }
        if (row.SourceInput != script.InputSlot)
        {
            issues.Add(Issue(path + ".sourceInput", "saved-rule.step.unsupported-edit"));
            return null;
        }
        return original with
        {
            Name = script.Script.Name,
            Sha256 = script.Script.Sha256,
            Language = script.Language switch
            {
                UserScriptLanguage.Python => "python",
                UserScriptLanguage.PowerShell => "powershell",
                _ => throw new InvalidOperationException("Unadmitted script language."),
            },
            InputSlot = script.InputSlot,
            TimeoutSeconds = script.TimeoutSeconds,
            Parameters = ReadParameters(script, path, issues),
        };
    }

    private static ImmutableArray<SavedRuleValue> ReadParameters(UserScriptSequenceStep script,
        string path, List<UiPortFieldIssue> issues)
    {
        ImmutableArray<SavedRuleValue>.Builder parameters = ImmutableArray.CreateBuilder<SavedRuleValue>();
        int parameterIndex = 0;
        foreach (JsonProperty parameter in script.Parameters.EnumerateObject())
        {
            string field = FormattableString.Invariant($"{path}.parameters[{parameterIndex++}].id");
            try
            {
                string name = parameter.Name;
                if (!ValidateText(name, field, issues))
                {
                    continue;
                }
                YamlScalarKind? kind = parameter.Value.ValueKind switch
                {
                    JsonValueKind.String => YamlScalarKind.String,
                    JsonValueKind.Number => YamlScalarKind.Integer,
                    JsonValueKind.True or JsonValueKind.False => YamlScalarKind.Boolean,
                    JsonValueKind.Null => YamlScalarKind.Null,
                    JsonValueKind.Undefined or JsonValueKind.Object or JsonValueKind.Array => null,
                    _ => null,
                };
                if (kind is null)
                {
                    issues.Add(Issue(path + ".parameters." + name, "saved-rule.step.unsupported-edit"));
                    continue;
                }
                field = FormattableString.Invariant($"{path}.parameters[{parameterIndex - 1}].value");
                string value = kind == YamlScalarKind.String ? parameter.Value.GetString()! : parameter.Value.GetRawText();
                if (ValidateText(value, field, issues))
                {
                    parameters.Add(new SavedRuleValue(name, IcRuleBinder.Fact(new YamlScalar(kind.Value,
                        value, new SourceMark(1, 1)))));
                }
            }
            catch (InvalidOperationException)
            {
                // JSON escape syntax is admitted before surrogate pairs are decoded.
                issues.Add(Issue(field, "saved-rule.step.InvalidScalar"));
            }
            catch (IcBindingException error)
            {
                issues.Add(Issue(field,
                    "saved-rule.step." + error.Error.Code.ToString()));
            }
        }
        if (IcFileIdIndex.Create(parameters.Select(static (parameter, index) => new IdDeclaration(
            "parameter", parameter.Id, new SourceMark(index + 1, 1)))) is IcFileResult<IcFileIdIndex>.Failure duplicate)
        {
            issues.Add(Issue(FormattableString.Invariant($"{path}.parameters[{duplicate.Error.Mark.Line - 1}].id"),
                "saved-rule.step." + duplicate.Error.Code.ToString()));
        }
        return parameters.ToImmutable();
    }
}
