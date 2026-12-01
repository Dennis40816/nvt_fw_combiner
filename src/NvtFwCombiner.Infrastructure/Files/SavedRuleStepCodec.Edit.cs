// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class SavedRuleStepCodec
{
    public SavedRuleStepText WriteSteps(
        SavedRuleFileSession session, SavedRuleStepProjection.Ready rows)
    {
        (BoundSavedRule? bound, ImmutableArray<UiPortFieldIssue> admission) = BindSession(session);
        if (bound is null)
        {
            return new SavedRuleStepText(null, admission);
        }
        List<UiPortFieldIssue> issues = [];
        Dictionary<SourceMark, string> locations = [];
        List<IdDeclaration> ids = [];
        SavedRuleDocument candidate = bound.Document with
        {
            Pre = ReplaceRows(session, bound.Layout, "pre", rows.Pre, locations, ids, issues),
            Steps = ReplaceRows(session, bound.Layout, "steps", rows.Steps, locations, ids, issues),
            Post = ReplaceRows(session, bound.Layout, "post", rows.Post, locations, ids, issues),
        };
        if (issues.Count > 0)
        {
            return new SavedRuleStepText(null, [.. issues]);
        }
        // Reuse the canonical id index for UI ids, including anonymous/script
        // display ids; SavedRuleReader also checks persisted built-in ids.
        if (IcFileIdIndex.Create(ids) is IcFileResult<IcFileIdIndex>.Failure duplicate)
        {
            return new SavedRuleStepText(null, [Issue(locations.GetValueOrDefault(duplicate.Error.Mark, "$.steps"),
                "saved-rule.step." + duplicate.Error.Code.ToString(), duplicate.Error.Subject)]);
        }
        SavedRuleResult<BoundSavedRule> validated = SavedRuleBinder.Bind(candidate, catalog, history,
            contentHashes, SavedRuleScope.UserRule);
        if (!validated.Succeeded)
        {
            return new SavedRuleStepText(null, Issues(validated.Diagnostics, locations, candidate));
        }
        SavedRuleResult<string> written = SavedRuleWriter.Write(candidate, SavedRuleScope.UserRule);
        return new SavedRuleStepText(written.Value, Issues(written.Diagnostics, locations, candidate));
    }

    private ImmutableArray<SavedRuleStep> ReplaceRows(SavedRuleFileSession session, IcLayout layout,
        string phase, ImmutableArray<RuleRunStep> rows, Dictionary<SourceMark, string> locations,
        List<IdDeclaration> ids, List<UiPortFieldIssue> issues)
    {
        if (rows.IsDefault)
        {
            issues.Add(Issue("$." + phase, "saved-rule.step.invalid-list"));
            return [];
        }
        ImmutableArray<SavedRuleStep>.Builder declarations = ImmutableArray.CreateBuilder<SavedRuleStep>();
        for (int index = 0; index < rows.Length; index++)
        {
            string path = Path(phase, index);
            RuleRunStep row = rows[index];
            if (row is null || row.Id is null)
            {
                issues.Add(Issue(path + ".id", "saved-rule.step.invalid-row"));
                continue;
            }
            if (!ValidateRowText(row, path, issues))
            {
                continue;
            }
            SourceMark mark = new(ids.Count + 1, 1);
            locations[mark] = path + ".id";
            ids.Add(new IdDeclaration("step", row.Id, mark));
            if (row.Handle is not StepHandle handle || !ReferenceEquals(handle.Owner, this) ||
                !ReferenceEquals(handle.Session, session))
            {
                issues.Add(Issue(path + ".handle", "saved-rule.step.stale-handle"));
                continue;
            }
            string? unsupported = !row.Enabled ? ".enabled" : row.Notes is not null ? ".notes"
                : row.Conditions.IsDefaultOrEmpty ? null : ".conditions";
            if (unsupported is not null)
            {
                issues.Add(Issue(path + unsupported, "saved-rule.step.unsupported-edit"));
                continue;
            }
            SavedRuleStep? declaration = handle.Declaration is SavedRuleStep.BuiltIn builtIn
                ? ReplaceBuiltIn(row, handle, builtIn, layout, path, mark, locations, issues)
                : ReplaceScript(row, handle, (SavedRuleStep.Script)handle.Declaration, phase, path, issues);
            if (declaration is not null)
            {
                declarations.Add(declaration);
            }
        }
        return declarations.ToImmutable();
    }

    private static SavedRuleStep.BuiltIn? ReplaceBuiltIn(RuleRunStep row, StepHandle handle,
        SavedRuleStep.BuiltIn original, IcLayout layout, string path, SourceMark mark,
        Dictionary<SourceMark, string> locations, List<UiPortFieldIssue> issues)
    {
        IcStep declaration = original.Declaration;
        string? expectedInput = declaration.From is { } from && layout.Inputs.ContainsKey(from.Space) ? from.Space : null;
        string? unsupported = row.Kind != Kind(declaration.Kind) ? ".kind" : row.Script is not null ? ".script"
            : !StringComparer.Ordinal.Equals(row.SourceInput, expectedInput) ? ".sourceInput" : null;
        if (unsupported is not null)
        {
            issues.Add(Issue(path + unsupported, "saved-rule.step.unsupported-edit"));
            return null;
        }
        return new SavedRuleStep.BuiltIn(declaration with
        {
            Id = declaration.Id is null && row.Id == handle.ProjectedId ? null : row.Id,
            Mark = mark,
            From = ReplaceEndpoint(declaration.From, row.InputRange, layout, path + ".from",
                new SourceMark(mark.Line, 2), locations, issues),
            To = ReplaceEndpoint(declaration.To, row.OutputRange, layout, path + ".to",
                new SourceMark(mark.Line, 3), locations, issues),
        });
    }

    private static IcEndpoint.Region? ReplaceEndpoint(IcEndpoint? original, FirmwareAddressedRange? requested,
        IcLayout layout, string path, SourceMark mark, Dictionary<SourceMark, string> locations,
        List<UiPortFieldIssue> issues)
    {
        locations[mark] = path;
        if (requested is null)
        {
            return null;
        }
        if (original is not IcEndpoint.Region region)
        {
            issues.Add(Issue(path + ".region", "saved-rule.step.region-reference-required"));
            return null;
        }
        // Retain omitted length/offset spelling when the exposed value is
        // unchanged. The binder owns space and region containment admission.
        IcEndpoint.Region replacement = requested == Range(layout, original) ? region with { Mark = mark }
            : new IcEndpoint.Region(requested.AddressSpaceId, region.RegionId,
                checked(requested.Range.Start - layout.Regions[region.RegionId].Range.Start), requested.Range.Length, mark);
        try
        {
            _ = IcRuleRanges.Resolve(layout, replacement);
        }
        catch (IcBindingException error)
        {
            issues.Add(Issue(path, "saved-rule.step.InvalidRange", error.Error.Code.ToString()));
        }
        return replacement;
    }
}
