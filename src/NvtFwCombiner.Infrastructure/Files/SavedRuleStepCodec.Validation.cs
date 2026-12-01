// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using System.Text;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class SavedRuleStepCodec
{
    private static bool HasComments(string text)
    {
        using StringReader reader = new(text.TrimStart('\uFEFF'));
        while (reader.ReadLine() is { } line)
        {
            if (line.TrimStart().StartsWith('#'))
            {
                return true;
            }
        }
        return false;
    }

    private static bool ValidateRowText(RuleRunStep row, string path, List<UiPortFieldIssue> issues)
    {
        return ValidateText(row.Id, path + ".id", issues) &
            ValidateText(row.SourceInput, path + ".sourceInput", issues) &
            ValidateText(row.InputRange?.AddressSpaceId, path + ".from.space", issues) &
            ValidateText(row.OutputRange?.AddressSpaceId, path + ".to.space", issues) &
            ValidateText(row.Script?.InputSlot, path + ".input", issues);
    }

    private static bool ValidateText(string? text, string path, List<UiPortFieldIssue> issues)
    {
        if (text is null)
        {
            return true;
        }
        try
        {
            _ = new UTF8Encoding(false, true).GetByteCount(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            issues.Add(Issue(path, "saved-rule.step.InvalidScalar"));
            return false;
        }
    }

    private static string DiagnosticPath(SavedRuleDiagnostic diagnostic,
        Dictionary<SourceMark, string> locations, SavedRuleDocument? document)
    {
        if (diagnostic.Subject.StartsWith('$'))
        {
            return diagnostic.Subject;
        }
        if (diagnostic.Code == SavedRuleDiagnosticCode.MissingIc) { return "$.ic"; }
        if (diagnostic.Code == SavedRuleDiagnosticCode.MissingRule) { return "$.base"; }
        if (diagnostic.Code == SavedRuleDiagnosticCode.MissingLayout) { return "$.layout"; }
        if (document is not null)
        {
            for (int index = 0; index < document.Settings.Length; index++)
            {
                string id = document.Settings[index].Id;
                if ((diagnostic.Code is SavedRuleDiagnosticCode.MissingSetting or SavedRuleDiagnosticCode.AmbiguousSetting or
                    SavedRuleDiagnosticCode.InvalidField) &&
                    (diagnostic.Subject == id || diagnostic.Subject == "setting." + id))
                {
                    string field = diagnostic.Code is SavedRuleDiagnosticCode.MissingSetting or
                        SavedRuleDiagnosticCode.AmbiguousSetting ? ".id" : ".value";
                    return "$.settings[" + index.ToString(CultureInfo.InvariantCulture) + "]" + field;
                }
            }
            if (diagnostic.Code == SavedRuleDiagnosticCode.MissingInput)
            {
                for (int index = 0; index < document.Inputs.Length; index++)
                {
                    if (document.Inputs[index].Id == diagnostic.Subject)
                    {
                        return "$.inputs[" + index.ToString(CultureInfo.InvariantCulture) + "].id";
                    }
                }
            }
        }
        string path = locations.GetValueOrDefault(diagnostic.Mark, "$.layout");
        return diagnostic.Code is SavedRuleDiagnosticCode.MissingInvocation or SavedRuleDiagnosticCode.UnknownIntegrity &&
            (path.EndsWith(".kind", StringComparison.Ordinal) || path.EndsWith(".id", StringComparison.Ordinal))
            ? path[..path.LastIndexOf('.')] + ".run"
            : path + (diagnostic.Code == SavedRuleDiagnosticCode.InvalidAddressSpace ? ".space" : string.Empty);
    }
}
