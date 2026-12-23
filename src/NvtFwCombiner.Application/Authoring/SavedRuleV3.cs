using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Inspection selects one format. Refusals carry issues and no usable rule.</summary>
public sealed record SavedRuleInspection(
    SavedRuleV2InspectionResult? V2,
    SavedRuleV3? V3,
    IReadOnlyList<SavedRuleValidationIssue> Issues);

/// <summary>Customized Merge layout whose source references are ordinal slot names.</summary>
public sealed record SavedRuleV3(
    string Name, string Ic, GeneralMergeDraftState Layout, ImmutableArray<UserScriptIdentity> Scripts)
{
    /// <summary>Global scripts this rule leaves unchecked. An empty list is not written (ADR 0086).</summary>
    public ImmutableArray<UserScriptIdentity> SkippedGlobalScripts { get; init; } = [];

    /// <summary>Distinct slots in first-use order.</summary>
    public IEnumerable<string> Slots => Layout.Mappings.Rows.Select(row => row.Source.Reference)
        .Distinct(StringComparer.Ordinal);

    /// <summary>Reserves a distinct ordinal slot for a previously unnamed source.</summary>
    public static string AllocateSlot(string stem, ISet<string> used)
    {
        ArgumentNullException.ThrowIfNull(stem);
        ArgumentNullException.ThrowIfNull(used);
        string basis = new([.. stem.SkipWhile(c => !char.IsAsciiLetterOrDigit(c))
            .Where(UserScriptRequest.IsPlainIdCharacter)]);
        if (basis.Length == 0) { basis = "slot"; }
        string slot = basis;
        for (int suffix = 2; !used.Add(slot); suffix++)
        {
            slot = FormattableString.Invariant($"{basis}-{suffix}");
        }
        return slot;
    }

    /// <summary>Validates before atomic replacement and preserves all selected inputs.</summary>
    public async Task<SavedRuleValidationIssue?> SaveAsync(
        ISavedRuleAuthoring authoring, ILocalFileStore files, string destination,
        IEnumerable<string> selectedPaths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authoring);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        ArgumentNullException.ThrowIfNull(selectedPaths);
        if (authoring.WriteSavedRuleV3(this, out byte[]? bytes) is { } issue)
        {
            return issue;
        }

        try
        {
            foreach (string path in selectedPaths.Distinct(StringComparer.Ordinal))
            {
                if (destination == path ||
                    await files.RefersToSameFileAsync(destination, path, cancellationToken).ConfigureAwait(false))
                {
                    return new("saved-rule.destination.input", "The destination is a selected BIN.", destination);
                }
            }
            await files.WriteAsync(destination, bytes, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new("saved-rule.write.failed", error.Message, destination);
        }
    }

    /// <summary>Checks the layout using the minimum BIN length each copy requires.</summary>
    public SavedRuleValidationIssue? ValidateLayout()
    {
        if (string.IsNullOrWhiteSpace(Ic))
        {
            return new("saved-rule.string.required", "An IC ID is required.", "$.ic");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            return new("saved-rule.string.required", "A rule name is required.", "$.name");
        }

        GeneralMappingDraftState mappings = Layout.Mappings;
        if (mappings.Rows.Count == 0)
        {
            return new("saved-rule.copies.empty", "At least one copy is required.", "$.copies");
        }

        for (int index = 0; index < mappings.Rows.Count; index++)
        {
            string slot = mappings.Rows[index].Source.Reference;
            if (!UserScriptRequest.IsPlainId(slot) || !char.IsAsciiLetterOrDigit(slot[0]))
            {
                return new("saved-rule.slot.invalid", $"Invalid slot name '{slot}'.", $"$.copies[{index}].from");
            }
        }

        GeneralAuthoringAdmissionResult admission = GeneralAuthoringAdmissionUseCase.ResolveCandidate(
            mappings, Layout.OutputInitializer.Capacity,
            GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy(Ic, mappings),
            mappings.Rows.ToDictionary(row => row.MappingId, row => row.SourceRange.EndExclusive, StringComparer.Ordinal));
        if (admission.Issues.Count == 0)
        {
            return null;
        }

        GeneralAuthoringAdmissionIssue issue = admission.Issues[0];
        string path = issue.MappingIds.Count == 0 ? "$.copies" :
            $"$.copies[{mappings.Rows.TakeWhile(row => row.MappingId != issue.MappingIds[^1]).Count()}]";
        return new(issue.Code, issue.Message, path);
    }

    /// <summary>Binds ordinal slots to adapter-resolved file paths without opening any input.</summary>
    public SavedRuleValidationIssue? ToDraft(
        IReadOnlyDictionary<string, string> bindings, out GeneralMergeDraftState? draft)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        draft = null;
        var paths = new Dictionary<string, string>(bindings, StringComparer.Ordinal);
        if (paths.Keys.Except(Slots, StringComparer.Ordinal).FirstOrDefault() is { } unknown)
        {
            return new("saved-rule.slot.unknown", $"Unknown slot '{unknown}'.", "$.copies");
        }

        List<GeneralMappingDraftRow> rows = [];
        foreach (GeneralMappingDraftRow row in Layout.Mappings.Rows)
        {
            string slot = row.Source.Reference;
            if (!paths.TryGetValue(slot, out string? path) || string.IsNullOrWhiteSpace(path))
            {
                return new("saved-rule.slot.missing", $"Missing binding for '{slot}'.", $"$.copies[{rows.Count}].from");
            }

            rows.Add(row.RebindSelectedFile(path));
        }

        draft = new(Layout.OutputInitializer, new GeneralMappingDraftState(rows));
        return null;
    }

    /// <summary>Replaces file selections and stamps with one slot per source file.</summary>
    public static SavedRuleValidationIssue? FromDraft(
        GeneralMergeDraftState draft, string name, string ic,
        IReadOnlyDictionary<string, string> slotsByFile, out SavedRuleV3? rule)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(slotsByFile);
        rule = null;
        List<GeneralMappingDraftRow> rows = [];
        Dictionary<string, string> files = new(StringComparer.Ordinal);
        foreach (GeneralMappingDraftRow row in draft.Mappings.Rows)
        {
            string file = row.Source.Reference;
            if (!slotsByFile.TryGetValue(file, out string? slot) || string.IsNullOrWhiteSpace(slot) ||
                (files.TryGetValue(slot, out string? previous) && previous != file))
            {
                return new("saved-rule.slot.invalid", "Assign a distinct slot to each file.", $"$.copies[{rows.Count}].from");
            }

            files[slot] = file;
            rows.Add(new GeneralMappingDraftRow(
                GeneralMergeIds.MappingId(rows.Count + 1), ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(slot), row.SourceRange,
                CompositionAddressSpaceIds.OutputImage, row.TargetRange, OverlapPolicy.Reject, 1,
                GeneralAuthoringMappingUseCase.DefaultMappingReason, GeneralMergeIds.OutputRegionId,
                fileRangePreset: GeneralMappingFileRangePreset.SourceSlice));
        }

        SavedRuleV3 candidate = new(name, ic, new(draft.OutputInitializer, new GeneralMappingDraftState(rows)), []);
        SavedRuleValidationIssue? issue = candidate.ValidateLayout();
        if (issue is null)
        {
            rule = candidate;
        }

        return issue;
    }
}
