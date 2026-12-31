using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Path-free rules and Customized Merge drafts retain the same ordered copies.</summary>
public sealed class SavedRuleV3Tests
{
    /// <summary>Two slices of a single file share a slot. Slot case remains significant.</summary>
    [Fact]
    public void RebindingPreservesEveryRowAndExplicitFill()
    {
        GeneralMergeDraftState draft = Draft();
        var slots = new Dictionary<string, string>
        {
            [Path.GetFullPath("a.bin")] = "1.A-b_c",
            [Path.GetFullPath("b.bin")] = "1.a-b_c",
        };

        SavedRuleV3 rule = Rule(draft, slots);
        Assert.Null(rule.ValidateLayout());
        Assert.Equal(["1.A-b_c", "1.a-b_c"], rule.Slots);
        Assert.Equal(["1.A-b_c", "1.a-b_c", "1.A-b_c"],
            rule.Layout.Mappings.Rows.Select(row => row.SourceReference));
        Assert.Empty(rule.Scripts);
        var incomplete = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["1.A-b_c"] = Path.GetFullPath("a.bin"),
        };
        Assert.Equal(new SavedRuleValidationIssue("saved-rule.slot.missing", "Missing binding for '1.a-b_c'.",
            "$.copies[1].from"), rule.ToDraft(incomplete, out GeneralMergeDraftState? partialDraft));
        Assert.Null(partialDraft);

        Assert.Null(rule.ToDraft(slots.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal),
            out GeneralMergeDraftState? rebound));
        Assert.NotNull(rebound);
        Assert.Equal(draft.OutputInitializer, rebound.OutputInitializer);
        Assert.True(draft.Mappings.HasSameValue(rebound.Mappings));
    }

    /// <summary>Missing, unknown and case-mismatched bindings never produce partial drafts.</summary>
    [Theory]
    [InlineData("a", "saved-rule.slot.missing", "$.copies[1].from")]
    [InlineData("A", "saved-rule.slot.unknown", "$.copies")]
    [InlineData("extra", "saved-rule.slot.unknown", "$.copies")]
    public void InvalidBindingsHaveStableIssues(string key, string code, string path)
    {
        var slots = new Dictionary<string, string>
        {
            [Path.GetFullPath("a.bin")] = "a",
            [Path.GetFullPath("b.bin")] = "b",
        };
        SavedRuleV3 rule = Rule(Draft(), slots);
        var bindings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [key] = "input.bin" };
        SavedRuleValidationIssue? issue = rule.ToDraft(bindings, out GeneralMergeDraftState? draft);
        Assert.Null(draft);
        Assert.Equal(code, issue!.Code);
        Assert.Equal(path, issue.Path);
    }

    private static SavedRuleV3 Rule(GeneralMergeDraftState draft, Dictionary<string, string> slots)
    {
        return new("Test", "NT51929", new(draft.OutputInitializer, new GeneralMappingDraftState(
            draft.Mappings.Rows.Select(row => row.RebindSelectedFile(slots[row.SourceReference])))), []);
    }

    private static GeneralMergeDraftState Draft()
    {
        static GeneralMappingDraftRow Row(int index, string file, string start, string target)
        {
            return GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                GeneralMergeIds.MappingId(index), Path.GetFullPath(file), start, target, "2").Mapping!;
        }

        return new(new GeneralMergeOutputInitializer(8, 0xA5), new GeneralMappingDraftState(
            [Row(1, "a.bin", "4", "6"), Row(2, "b.bin", "0", "2"), Row(3, "a.bin", "0", "0")]));
    }
}
