using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Protected section purpose and source stay separate in the shared presentation.</summary>
public sealed class MemorySourcePresentationTests
{
    /// <summary>Application initialization facts are localized without reclassifying operations.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnassignedSourceDoesNotClaimFillWhenWritesExistOrInitializationIsUnknown(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        foreach ((bool isInitialization, string value, string detail) in new[] { text.GetMemoryUnassignedSource(null) })
        {
            Assert.False(isInitialization);
            Assert.Equal(chinese ? "未指定" : "Not assigned", value);
            Assert.Equal(chinese ? "此範圍未指定輸入來源。" : "No input source is assigned to this range.", detail);
        }
        Assert.Equal((true, "0xA5", chinese ? "目前計畫沒有寫入此範圍。" : "No writes planned for this range."), text.GetMemoryUnassignedSource(0xA5));
        Assert.Equal(chinese ? "保留區" : "Reserved", text.GetMemoryContentTitle(MemoryContentRole.Reserved, CtrlRamRegionRole.Other));
    }

    /// <summary>Panel details retain localized customer purpose, source, initialization and processing facts.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CustomerInformationShowsSectionAndSourceInOutputLayoutDetails(bool dark, bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        CompositionOperation[] operations =
        [
            CompositionOperation.CopyRange("copy-dp", 0, "dp", new ByteRange(0, 0x1000),
                "output", new ByteRange(0x37000, 0x1000), OverlapPolicy.Reject, "test copy"),
        ];
        MemoryCoverageSegmentViewModel segment = new(
            "0x37000-0x37FFF (len 0x1000)", "DP BIN",
            text.FormatMemoryLayoutTechnicalDetail("customer-info", 0xFF, operations),
            MemoryCoverageFillRole.Neutral, 10,
            disposition: MemoryWorkflowDisposition.WillWrite,
            text: text, addressRangeLabel: "0x37000-0x37FFF", lengthLabel: "len 0x1000",
            compactDetail: text.GetMemoryPlanDetail(MemoryPlanDetailKind.ProtectedCustomerInformationFromDp),
            contentRole: MemoryContentRole.CustomerInformation, rangeStart: 0x37000, rangeEndExclusive: 0x38000,
            addressSpaceId: "flash",
            processingFacts: text.FormatMemoryLayoutTechnicalFacts("customer-info", 0xFF, operations));
        string title = chinese ? "客戶資訊" : "Customer information";
        string sourceCaption = chinese ? "來源：DP BIN" : "Source: DP BIN";
        Assert.Equal(title, segment.DisplayTitle);
        Assert.Equal(sourceCaption, segment.SourceCaption);
        Assert.Contains(title, segment.AccessibleDetail, StringComparison.Ordinal);
        Assert.Contains(sourceCaption, segment.AccessibleDetail, StringComparison.Ordinal);
        Assert.Equal(MemoryCoverageFillRole.Neutral, segment.FillRole);
        Assert.False(segment.UsesKeptPattern);

        OutputLayoutPanelModel model = new([segment], text: text);
        using OutputLayoutPanelTestHost host = new(model, dark: dark, language: language);
        Button row = host.Row("1");
        Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && (block.Text == title) && (block.Bounds.Width > 0));
        string accessibleName = Assert.IsType<string>(AutomationProperties.GetName(row));
        Assert.Contains(title, accessibleName, StringComparison.Ordinal);
        Assert.Contains(sourceCaption, accessibleName, StringComparison.Ordinal);
        Assert.Contains(segment.AddressRangeLabel, accessibleName, StringComparison.Ordinal);
        Assert.Contains(segment.CompactDetail, accessibleName, StringComparison.Ordinal);
        Assert.Contains(segment.Detail, accessibleName, StringComparison.Ordinal);

        host.Click(row);
        Control body = OutputLayoutPanelTestHost.Body(row);
        Assert.True(body.IsEffectivelyVisible);
        string?[] visible = [.. body.GetVisualDescendants().OfType<TextBlock>()
            .Where(static block => block.IsEffectivelyVisible && (block.Bounds.Width > 0))
            .Select(static block => block.Text)];
        Assert.Contains(text.MemoryTargetAddressLabel, visible);
        Assert.Contains("0x37000-0x37FFF", visible);
        Assert.Contains("0x1000 (4 KiB)", visible);
        Assert.Contains(chinese ? "來源" : "Source", visible);
        Assert.Contains("DP BIN", visible);
        Assert.Contains(segment.CompactDetail, visible);

        Button technical = host.Technical("1");
        Assert.Equal(chinese ? "技術細節" : "Technical details", AutomationProperties.GetName(technical));
        Assert.False(OutputLayoutPanelTestHost.Body(technical).IsVisible);
        host.Click(technical);
        Control disclosure = OutputLayoutPanelTestHost.Body(technical);
        Assert.True(disclosure.IsEffectivelyVisible);
        string?[] facts = [.. disclosure.GetVisualDescendants().OfType<TextBlock>()
            .Where(static block => block.IsEffectivelyVisible && (block.Bounds.Width > 0))
            .Select(static block => block.Text)];
        Assert.Contains("flash", facts);
        Assert.Contains(chinese ? "區域 ID" : "Region ID", facts);
        Assert.Contains("customer-info", facts);
        Assert.Contains(chinese ? "輸出初始化" : "Initialization", facts);
        Assert.Contains(chinese ? "0xFF（寫入前）" : "0xFF (before writes)", facts);
        Assert.Contains(chinese ? "編譯操作" : "Operation", facts);
        Assert.Contains(chinese ? "copy-dp（順序 0）" : "copy-dp (Sequence 0)", facts);
        foreach (MemoryRegionFact fact in segment.ProcessingFacts)
        {
            Assert.Contains(fact.Label, facts);
            Assert.Contains(fact.Value, facts);
        }
    }

    /// <summary>Unchanged roles retain their original heading and do not gain a blank caption row.</summary>
    [Theory]
    [InlineData(MemoryContentRole.Dp)]
    [InlineData(MemoryContentRole.Tp)]
    [InlineData(MemoryContentRole.Reserved)]
    public void OtherRolesRetainSourceHeadingWithoutExtraCaption(MemoryContentRole role)
    {
        var segment = new MemoryCoverageSegmentViewModel("0x00000-0x0000F", "Existing source", "Existing detail", MemoryCoverageFillRole.Neutral, 10, contentRole: role);
        Assert.Equal("Existing source", segment.DisplayTitle);
        Assert.False(segment.HasSourceCaption);
        Assert.Empty(segment.SourceCaption);
    }
}
