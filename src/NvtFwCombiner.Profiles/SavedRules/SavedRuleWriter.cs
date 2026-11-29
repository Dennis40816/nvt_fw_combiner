using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

// Canonical UTF-8 text has a fixed field order, ordinal keyed collections,
// preserved operation order, LF separators and exactly one final LF. No IO.
internal static class SavedRuleWriter
{
    internal static SavedRuleResult<string> Write(SavedRuleDocument document, SavedRuleScope scope)
    {
        ArgumentNullException.ThrowIfNull(document);
        StringBuilder text = new();
        Line(text, 0, "schema-version", document.SchemaVersion.ToString(CultureInfo.InvariantCulture));
        Line(text, 0, "rule", Quote(document.RuleId));
        Line(text, 0, "ic", Quote(document.IcId));
        Line(text, 0, "layout", Quote(document.LayoutId));
        if (document.BaseRuleId is { } parent)
        {
            Line(text, 0, "base", Quote(parent));
        }

        if (document.IcContentHash is { } hash)
        {
            Line(text, 0, "content-hash", Quote(hash));
        }

        Values(text, 0, "settings", document.Settings);
        Line(text, 0, "inputs", document.Inputs.IsEmpty ? "[]" : string.Empty);
        foreach (SavedRuleInput input in document.Inputs.OrderBy(static input => input.Id, StringComparer.Ordinal))
        {
            Item(text, 2);
            Line(text, 4, "id", Quote(input.Id));
            Line(text, 4, "file", Quote(input.File));
        }

        try
        {
            if (!document.SkippedGlobalScripts.IsEmpty)
            {
                Line(text, 0, "skip-global-scripts", string.Empty);
                foreach (SavedRuleSkippedScript skipped in document.SkippedGlobalScripts)
                {
                    Item(text, 2);
                    Line(text, 4, "name", Quote(skipped.Name));
                    Line(text, 4, "sha256", Quote(skipped.Sha256));
                }
            }
            Steps(text, "pre", document.Pre, scope);
            Steps(text, "steps", document.Steps, scope);
            Steps(text, "post", document.Post, scope);
        }
        catch (SavedRuleAdmissionException error)
        {
            return new SavedRuleResult<string>(null, [error.Diagnostic]);
        }

        string output = text.ToString();
        SavedRuleResult<SavedRuleDocument> admitted = SavedRuleReader.Read(output, scope);
        return new SavedRuleResult<string>(admitted.Succeeded ? output : null, admitted.Diagnostics);
    }

    private static void Values(StringBuilder text, int indent, string key, ImmutableArray<SavedRuleValue> values)
    {
        Line(text, indent, key, values.IsEmpty ? "[]" : string.Empty);
        foreach (SavedRuleValue value in values.OrderBy(static value => value.Id, StringComparer.Ordinal))
        {
            Item(text, indent + 2);
            Line(text, indent + 4, "id", Quote(value.Id));
            Line(text, indent + 4, "value", value.Value.Kind switch
            {
                YamlScalarKind.String => Quote(value.Value.Text),
                YamlScalarKind.Boolean or YamlScalarKind.Integer => value.Value.Text,
                YamlScalarKind.Null => "null",
                _ => throw new InvalidOperationException("Unknown scalar kind."),
            });
        }
    }

    private static void Steps(StringBuilder text, string key, ImmutableArray<SavedRuleStep> steps, SavedRuleScope scope)
    {
        Line(text, 0, key, steps.IsEmpty ? "[]" : string.Empty);
        foreach (SavedRuleStep step in steps)
        {
            if (step is SavedRuleStep.Script script)
            {
                Item(text, 2);
                Line(text, 4, "kind", Quote("script"));
                Line(text, 4, "name", Quote(script.Name));
                if (script.Phase is { } phase) { Line(text, 4, "phase", Quote(phase)); }
                if (script.Sha256 is { } sha256) { Line(text, 4, "sha256", Quote(sha256)); }
                if (script.Language is { } language) { Line(text, 4, "language", Quote(language)); }
                if (script.InputSlot is { } input) { Line(text, 4, "input", Quote(input)); }
                if (script.TimeoutSeconds != 60)
                {
                    Line(text, 4, "timeout", script.TimeoutSeconds.ToString(CultureInfo.InvariantCulture));
                }
                Values(text, 4, "parameters", script.Parameters);
            }
            else
            {
                BuiltIn(text, ((SavedRuleStep.BuiltIn)step).Declaration, scope);
            }
        }
    }

    private static void BuiltIn(StringBuilder text, IcStep step, SavedRuleScope scope)
    {
        string? kind = step.Kind switch
        {
            IcStepKind.Fill => "fill",
            IcStepKind.Patch => "patch",
            IcStepKind.Transform => "transform",
            IcStepKind.Integrity => "integrity",
            IcStepKind.Copy or IcStepKind.Replace or IcStepKind.Initialize or IcStepKind.Overlay or IcStepKind.CheckNonUniform => null,
            _ => null,
        };
        if (kind is null || !step.When.Conditions.IsEmpty || step.Initial is not null ||
            step.InitializeTargetSpace is not null || !step.OverlaySources.IsEmpty ||
            !step.FromFields.IsEmpty || step.Diagnostic is not null)
        {
            throw Invalid(step, scope);
        }

        Item(text, 2);
        Line(text, 4, "kind", Quote(kind));
        if (step.Id is { } id)
        {
            Line(text, 4, "id", Quote(id));
        }

        Endpoint(text, "from", step.From, scope);
        Endpoint(text, "to", step.To, scope);
        if (step.Fill is { } fill)
        {
            Line(text, 4, "fill", Quote(FormattableString.Invariant($"0x{fill:x2}")));
        }

        if (step.Scalar is { } scalar)
        {
            Line(text, 4, "scalar", scalar.StartsWith("0x", StringComparison.Ordinal) ? Quote(scalar) : scalar);
        }

        if (step.Addend is { } addend)
        {
            Line(text, 4, "addend", addend.ToString(CultureInfo.InvariantCulture));
        }

        if (step.Encoding is { } encoding)
        {
            Line(text, 4, "encoding", Quote(encoding));
        }

        if (step.Run is { } run)
        {
            Line(text, 4, "run", Quote(run));
        }

        if (step.Overlap is { } overlap)
        {
            Line(text, 4, "overlap", Quote(overlap switch
            {
                OverlapPolicy.Reject => "reject",
                OverlapPolicy.ReplaceExisting => "replace-existing",
                OverlapPolicy.AllowDeclared => throw Invalid(step, scope),
                _ => throw Invalid(step, scope),
            }));
        }
    }

    private static void Endpoint(StringBuilder text, string key, IcEndpoint? endpoint, SavedRuleScope scope)
    {
        if (endpoint is null)
        {
            return;
        }

        if (endpoint is not IcEndpoint.Region region)
        {
            throw new SavedRuleAdmissionException(new SavedRuleDiagnostic(
                SavedRuleDiagnosticCode.InvalidField, key, endpoint.Mark, scope));
        }

        Line(text, 4, key, string.Empty);
        Line(text, 6, "space", Quote(region.Space));
        Line(text, 6, "region", Quote(region.RegionId));
        Line(text, 6, "offset", Quote(FormattableString.Invariant($"0x{region.Offset:x}")));
        if (region.Length is { } length)
        {
            Line(text, 6, "length", Quote(FormattableString.Invariant($"0x{length:x}")));
        }
    }

    private static SavedRuleAdmissionException Invalid(IcStep step, SavedRuleScope scope)
    {
        return new SavedRuleAdmissionException(new SavedRuleDiagnostic(
            SavedRuleDiagnosticCode.InvalidField, step.Id ?? "step", step.Mark, scope));
    }

    private static string Quote(string value)
    {
        return "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
    }

    private static void Line(StringBuilder text, int indent, string key, string value)
    {
        _ = text.Append(' ', indent).Append(key).Append(':');
        if (value.Length > 0)
        {
            _ = text.Append(' ').Append(value);
        }

        _ = text.Append('\n');
    }

    private static void Item(StringBuilder text, int indent)
    {
        _ = text.Append(' ', indent).Append("-\n");
    }
}
