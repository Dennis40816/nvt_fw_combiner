// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>Less common admission and authoring refusals reuse the same bilingual, range-free issue list.</summary>
    [Theory]
    [InlineData("AB_TP_SOURCE_GEOMETRY_INVALID", "The TP inputs do not share a compatible source layout. Select complete, compatible BINs.", "TP 輸入沒有相容的來源配置，請選擇完整且相容的 BIN。", null)]
    [InlineData("AB_FORMAT_NOT_DECLARED", "AB format rules are unavailable for this IC", "此 IC 沒有可用的 AB 格式規則", "AbFormatNotDeclared")]
    [InlineData("AB_FORMAT_CONFIGURATION_INVALID", "The Event Buffer Format configuration is invalid", "Event Buffer Format 設定無效", "AbFormatConfigurationInvalid")]
    [InlineData("AB_FORMAT_PRIMARY_INVALID", "The TP FWConfig cannot be read", "無法讀取 TP 的 FWConfig", "AbPrimaryUnreadableNoInput")]
    [InlineData("AB_FORMAT_TOPOLOGY_REQUIRED", "The AB topology has not been selected", "尚未選擇 AB 拓撲", "AbFormatTopologyRequired")]
    [InlineData("AB_FORMAT_TOPOLOGY_UNEXPECTED", "This IC does not accept a topology selection", "此 IC 不接受拓撲選項", "AbFormatTopologyUnexpected")]
    [InlineData("AB_FORMAT_MAP_UNAVAILABLE", "No unique AB layout matches the format and topology", "沒有唯一的 AB 配置符合格式與拓撲", "AbFormatMapUnavailable")]
    [InlineData("AB_FORMAT_INPUT_INVALID", "The selected inputs do not match the AB input mode. Select the required inputs again.", "所選輸入與 AB 輸入模式不符，請重新選擇所需輸入。", null)]
    [InlineData("AB_FORMAT_ROUTE_UNAVAILABLE", "The detected AB format has no unique output route", "偵測到的 AB 格式沒有唯一的輸出路徑", "AbFormatRouteUnavailable")]
    [InlineData("AB_FORMAT_ROUTE_MISMATCH", "The compiled AB layout differs from the admitted format", "編譯的 AB 配置與通過檢查的格式不同", "AbFormatRouteMismatch")]
    [InlineData("AB_FORMAT_PUBLICATION_STALE", "The AB profile changed during inspection", "AB profile 在檢查期間已變更", "AbFormatPublicationStale")]
    [InlineData("upstream.compiler.refusal", "Merge cannot compile these inputs. Review the diagnostic code in Merge Issues.", "Merge 無法編譯這些輸入，請確認 Merge Issues 中的診斷代碼。", null)]
    public void AbPreCompilationRefusalsShareLocalizedRowsAndCardPlacement(
        string code, string english, string chinese, string? resourceKey)
    {
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            ShellTextResources text = ShellTextResources.For(language);
            string sentence = language == ShellLanguage.English ? english : chinese;
            CompositionIssue issue = new(code, "Raw producer diagnostic.");
            MergeIssueProjection projection = new();
            projection.Present(PreCompilationDiagnostics.FromRefusals([issue, new(code, issue.Message), issue]), text);
            IssueListItem item = Assert.Single(projection.Model!.Issues);
            Assert.Equal(IssueListSeverity.Error, item.Severity);
            Assert.Equal(sentence, item.Sentence);
            if (resourceKey is not null)
            {
                IssueMessage message = Assert.IsType<IssueMessage>(item.Message);
                Assert.Equal(text.Get(resourceKey), message.Headline);
                Assert.Equal(text.Get(code == "AB_FORMAT_PRIMARY_INVALID" ? "AbPrimaryAction" : resourceKey + "Action"), message.Action);
                Assert.Null(message.ValueSentence);
                Assert.Null(message.LocationText);
                Assert.Equal(code, message.Code);
            }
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
            projection.Present(PreCompilationDiagnostics.FromRefusals([]), text);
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
        projection.Present(PreCompilationDiagnostics.FromRefusals([a, b, a, b, a, b]), text, id => id == "tp-a-input" ? "TPA" : "TPB");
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
        Assert.DoesNotContain(issue.Code, slot.InputInspectionStatus, StringComparison.Ordinal);
        Assert.Contains(issue.Message, slot.InputInspectionStatus, StringComparison.Ordinal);
    }
}
