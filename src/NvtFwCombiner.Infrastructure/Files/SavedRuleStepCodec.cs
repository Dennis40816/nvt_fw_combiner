// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class SavedRuleStepCodec(IcRuleCatalog catalog, SavedRuleIdHistory history,
    ImmutableDictionary<string, string> contentHashes) : ISavedRuleStepCodec
{
    private readonly SavedRuleFileCodec _format = new();
    // ConditionalWeakTable synchronizes access. Metadata lives exactly as long
    // as its immutable admitted document; there is no disk/session registry.
    private readonly ConditionalWeakTable<SavedRuleFileDocument, SourceText> _sources = [];

    public SavedRuleFileValidation Read(string text)
    {
        SavedRuleFileValidation validation = _format.Read(text);
        if (validation.Document is { } document)
        {
            _sources.Add(document, new SourceText(text));
        }
        return validation;
    }

    public SavedRuleStepProjection ReadSteps(SavedRuleFileSession session)
    {
        (BoundSavedRule? bound, ImmutableArray<UiPortFieldIssue> issues) = BindSession(session);
        return bound is null
            ? new SavedRuleStepProjection.Refused(SavedRuleFileStatus.InvalidDocument, issues[0].Message)
            : new SavedRuleStepProjection.Ready(Project(session, bound, "pre", bound.Document.Pre),
                Project(session, bound, "steps", bound.Document.Steps), Project(session, bound, "post", bound.Document.Post));
    }

    private (BoundSavedRule? Bound, ImmutableArray<UiPortFieldIssue> Issues) BindSession(SavedRuleFileSession session)
    {
        if (!_sources.TryGetValue(session.Document, out SourceText? source))
        {
            return (null, [Issue("$", "saved-rule.steps.invalid-session")]);
        }
        // RestrictedYamlReader admits only whole-line comments. They are not
        // represented by its declarations; refuse editing rather than drop them.
        if (HasComments(source.Text))
        {
            return (null, [Issue("$.comments", "saved-rule.step.unsupported-edit")]);
        }
        SavedRuleResult<SavedRuleDocument> read = SavedRuleReader.Read(session.Document.CanonicalText, SavedRuleScope.UserRule);
        if (!read.Succeeded || read.Value is not { } document)
        {
            return (null, Issues(read.Diagnostics, []));
        }
        SavedRuleResult<BoundSavedRule> bound = SavedRuleBinder.Bind(document, catalog, history,
            contentHashes, SavedRuleScope.UserRule);
        return (bound.Value, Issues(bound.Diagnostics, Locations(document), document));
    }

    private ImmutableArray<RuleRunStep> Project(SavedRuleFileSession session, BoundSavedRule bound,
        string phase, ImmutableArray<SavedRuleStep> declarations)
    {
        ImmutableArray<RuleRunStep>.Builder rows = ImmutableArray.CreateBuilder<RuleRunStep>();
        HashSet<string> reservedIds = bound.Document.Pre.Concat(bound.Document.Steps).Concat(bound.Document.Post)
            .OfType<SavedRuleStep.BuiltIn>().Select(static step => step.Declaration.Id).OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        for (int index = 0; index < declarations.Length; index++)
        {
            SavedRuleStep declaration = declarations[index];
            string path = Path(phase, index);
            string id = declaration is SavedRuleStep.BuiltIn { Declaration.Id: { } declaredId } ? declaredId : "@" + path;
            if (declaration is not SavedRuleStep.BuiltIn { Declaration.Id: not null })
            {
                while (!reservedIds.Add(id))
                {
                    id = "@" + id;
                }
            }
            StepHandle handle = new(this, session, declaration, id, phase);
            if (declaration is SavedRuleStep.BuiltIn builtIn)
            {
                FirmwareAddressedRange? input = Range(bound.Layout, builtIn.Declaration.From);
                rows.Add(new RuleRunStep(id, handle, Kind(builtIn.Declaration.Kind),
                    input is not null && bound.Layout.Inputs.ContainsKey(input.AddressSpaceId) ? input.AddressSpaceId : null,
                    input, Range(bound.Layout, builtIn.Declaration.To), [], true, null));
            }
            else
            {
                SavedRuleStep.Script script = (SavedRuleStep.Script)declaration;
                rows.Add(new RuleRunStep(id, handle, RuleRunStepKind.Script, script.InputSlot, null, null, [], true, null)
                {
                    Script = ProjectScript(script),
                });
            }
        }
        return rows.ToImmutable();
    }

    private static FirmwareAddressedRange? Range(IcLayout layout, IcEndpoint? endpoint)
    {
        if (endpoint is null)
        {
            return null;
        }
        IcAddressedRange range = IcRuleRanges.Resolve(layout, endpoint);
        return new FirmwareAddressedRange(range.Space, range.Range);
    }

    private static RuleRunStepKind Kind(IcStepKind kind)
    {
        return kind switch
        {
            IcStepKind.Copy => RuleRunStepKind.Copy,
            IcStepKind.Replace => RuleRunStepKind.Replace,
            IcStepKind.Fill => RuleRunStepKind.Fill,
            IcStepKind.Patch => RuleRunStepKind.Patch,
            IcStepKind.Transform => RuleRunStepKind.Transform,
            IcStepKind.Integrity => RuleRunStepKind.Integrity,
            IcStepKind.Initialize => RuleRunStepKind.Initialize,
            IcStepKind.Overlay => RuleRunStepKind.Overlay,
            IcStepKind.CheckNonUniform => RuleRunStepKind.CheckNonUniform,
            _ => throw new InvalidOperationException("Unadmitted step kind."),
        };
    }

    private static string Path(string phase, int index)
    {
        return "$." + phase + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
    }

    private static UiPortFieldIssue Issue(string path, string code, string? detail = null)
    {
        return new UiPortFieldIssue(path, new UiPortMessage(code,
            ImmutableDictionary<string, RuleValue>.Empty.Add("field", new RuleValue.Text(path))
                .Add("detail", new RuleValue.Text(detail ?? path))));
    }

    private static ImmutableArray<UiPortFieldIssue> Issues(ImmutableArray<SavedRuleDiagnostic> diagnostics,
        Dictionary<SourceMark, string> locations, SavedRuleDocument? document = null)
    {
        return [.. diagnostics.Where(static diagnostic => diagnostic.Severity == SavedRuleDiagnosticSeverity.Error)
            .Select(diagnostic => Issue(DiagnosticPath(diagnostic, locations, document),
                "saved-rule.step." + diagnostic.Code.ToString(), diagnostic.Detail ?? diagnostic.Subject))];
    }

    private static Dictionary<SourceMark, string> Locations(SavedRuleDocument document)
    {
        Dictionary<SourceMark, string> locations = [];
        AddLocations("pre", document.Pre, locations);
        AddLocations("steps", document.Steps, locations);
        AddLocations("post", document.Post, locations);
        return locations;
    }

    private static void AddLocations(string phase, ImmutableArray<SavedRuleStep> steps,
        Dictionary<SourceMark, string> locations)
    {
        for (int index = 0; index < steps.Length; index++)
        {
            if (steps[index] is SavedRuleStep.BuiltIn builtIn)
            {
                string path = Path(phase, index);
                locations[builtIn.Declaration.Mark] = path + ".kind";
                if (builtIn.Declaration.From is { } from) { locations[from.Mark] = path + ".from"; }
                if (builtIn.Declaration.To is { } to) { locations[to.Mark] = path + ".to"; }
            }
        }
    }

    private sealed record SourceText(string Text);
    private sealed record StepHandle(SavedRuleStepCodec Owner, SavedRuleFileSession Session,
        SavedRuleStep Declaration, string ProjectedId, string Phase) : RuleRunHandle;
}
