// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>Less common admission and authoring refusals reuse the same bilingual, range-free issue list.</summary>
    [Theory]
    [InlineData("AB_TP_SOURCE_GEOMETRY_INVALID", "The TP inputs do not share a compatible source layout. Select complete, compatible BINs.", "TP 輸入沒有相容的來源配置，請選擇完整且相容的 BIN。")]
    [InlineData("AB_FORMAT_NOT_DECLARED", "AB format rules are unavailable for this IC. Review the IC profile.", "此 IC 沒有可用的 AB 格式規則，請確認 IC profile。")]
    [InlineData("AB_FORMAT_CONFIGURATION_INVALID", "Save a valid Event Buffer Format configuration before continuing.", "請先儲存有效的 Event Buffer Format 設定。")]
    [InlineData("AB_FORMAT_PRIMARY_INVALID", "The TP primary FWConfig is invalid. Select TP BINs with valid primary FWConfig data.", "TP 主要 FWConfig 無效，請選擇具有有效主要 FWConfig 資料的 TP BIN。")]
    [InlineData("AB_FORMAT_TOPOLOGY_REQUIRED", "Select the AB topology before continuing.", "請先選擇 AB 拓撲。")]
    [InlineData("AB_FORMAT_TOPOLOGY_UNEXPECTED", "This IC does not accept a topology selection. Review the IC selection.", "此 IC 不接受拓撲選項，請確認所選 IC。")]
    [InlineData("AB_FORMAT_MAP_UNAVAILABLE", "No unique AB layout matches the format and topology. Review the IC profile.", "沒有唯一的 AB 配置符合格式與拓撲，請確認 IC profile。")]
    [InlineData("AB_FORMAT_INPUT_INVALID", "The selected inputs do not match the AB input mode. Select the required inputs again.", "所選輸入與 AB 輸入模式不符，請重新選擇所需輸入。")]
    [InlineData("AB_FORMAT_ROUTE_UNAVAILABLE", "The detected AB format has no unique output route. Review the IC profile.", "偵測到的 AB 格式沒有唯一的輸出路徑，請確認 IC profile。")]
    [InlineData("AB_FORMAT_ROUTE_MISMATCH", "The compiled AB layout differs from the admitted format. Inspect the inputs again.", "編譯的 AB 配置與通過檢查的格式不同，請重新檢查輸入。")]
    [InlineData("AB_FORMAT_PUBLICATION_STALE", "The AB profile changed during inspection. Inspect the inputs again.", "AB profile 在檢查期間已變更，請重新檢查輸入。")]
    [InlineData("upstream.compiler.refusal", "AB Merge cannot compile these inputs. Review the diagnostic code in Merge Issues.", "AB Merge 無法編譯這些輸入，請確認 Merge Issues 中的診斷代碼。")]
    public void AbPreCompilationRefusalsShareLocalizedRowsAndCardPlacement(
        string code, string english, string chinese)
    {
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            ShellTextResources text = ShellTextResources.For(language);
            string sentence = language == ShellLanguage.English ? english : chinese;
            CompositionIssue issue = new(code, "Raw producer diagnostic.");
            MergeIssueProjection projection = new();
            projection.PublishFindings([], text, static _ => null,
                [issue, new(code, issue.Message), issue]);
            IssueListItem item = Assert.Single(projection.Model!.Issues);
            Assert.Equal(IssueListSeverity.Error, item.Severity);
            Assert.Equal(sentence, item.Sentence);
            Assert.Equal(code, Assert.Single(item.DetailLines));
            Assert.Empty(item.LocationChips);
            Assert.Empty(item.HexLocations);
            Assert.Equal(1, item.OccurrenceCount);
            foreach (string slotId in new[] { "tp-a-input", "tp-b-input", "dp-ab-input" })
            {
                FirmwareSlotViewModel slot = new(slotId, slotId, "Select BIN", FirmwareSlotKind.Tp);
                slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "Old diagnostic.");
                FirmwareInspectionProjection.ApplyAuthoringIssues(slot, [issue], text);
                Assert.DoesNotContain(code, slot.SemanticStateText, StringComparison.Ordinal);
                Assert.DoesNotContain(issue.Message, slot.SemanticStateText, StringComparison.Ordinal);
                Assert.Empty(slot.InputInspectionStatus);
                Assert.Empty(slot.InputAuthoringIssues);
            }
            projection.PublishFindings([], text, static _ => null);
            Assert.Null(projection.Model);
        }
    }

    /// <summary>Equal codes on distinct inputs remain distinct; copied batch diagnostics do not multiply rows.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbPreCompilationRowsRetainDistinctInputOwners(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        const string code = "firmware-config.chip-count-required";
        CompositionIssue a = new(code, "Raw diagnostic.", "tp-a-input");
        CompositionIssue b = new(code, "Raw diagnostic.", "tp-b-input");
        MergeIssueProjection projection = new();
        projection.PublishFindings([], text, id => id == "tp-a-input" ? "TPA" : "TPB", [a, b, a, b, a, b]);
        IssueListItem[] items = [.. projection.Model!.Issues];
        Assert.Equal(2, items.Length);
        Assert.Equal(["TPA"], items[0].LocationChips);
        Assert.Equal(["TPB"], items[1].LocationChips);
        Assert.All(items, item =>
        {
            Assert.Equal(IssueListSeverity.Error, item.Severity);
            Assert.Equal(code, Assert.Single(item.DetailLines));
            Assert.DoesNotContain(code, item.Sentence, StringComparison.Ordinal);
            Assert.Empty(item.HexLocations);
        });
    }

    /// <summary>The shared card entry point retains non-AB diagnostics instead of clearing their blockers.</summary>
    [Theory]
    [InlineData("merge-tp")]
    [InlineData("replace-base")]
    public void NonAbAuthoringIssuesRetainTheirExistingCard(string slotId)
    {
        FirmwareSlotViewModel slot = new(slotId, "Input", "Select BIN", FirmwareSlotKind.Tp);
        CompositionIssue issue = new("compilation.refused", "Original diagnostic.", slotId);
        FirmwareInspectionProjection.ApplyAuthoringIssues(slot, [issue], ShellTextResources.For(ShellLanguage.English));
        Assert.True(slot.BlocksBuild);
        Assert.Equal([issue], slot.InputAuthoringIssues);
        Assert.Contains(issue.Code, slot.InputInspectionStatus, StringComparison.Ordinal);
        Assert.Contains(issue.Message, slot.InputInspectionStatus, StringComparison.Ordinal);
    }
}
