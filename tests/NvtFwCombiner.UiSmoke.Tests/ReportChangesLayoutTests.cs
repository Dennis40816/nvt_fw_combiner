using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Rendered layout regressions for the Report Changes workspace.</summary>
public sealed class ReportChangesLayoutTests
{
    /// <summary>Expanded Run and mutation details leave the replay notice and complete range explanation reachable.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ExpandedRunKeepsMissingReplayAndRangeExplanationReachable(bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-expanded-changes");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            1280, 900, dark: dark, chinese: chinese);
        JsonNode report = JsonNode.Parse(ReportJsonSamples.ReplaceWithManyOutputDifferences(1, 1))!;
        report["OutputDifferences"]![0]!["Explanation"] = null;
        report["Mutations"] = new JsonArray(Enumerable.Range(0, 2).Select(index => (JsonNode)new JsonObject
        {
            ["OperationId"] = $"replace-ctrlram-{index}",
            ["TargetSpaceId"] = "output-image",
            ["TargetRange"] = new JsonObject { ["Start"] = index * 4, ["EndExclusive"] = (index + 1) * 4, ["Length"] = 4 },
            ["ChangedByteCount"] = 4,
            ["BeforeSha256"] = new string('1', 64),
            ["AfterSha256"] = new string('2', 64),
        }).ToArray());
        host.Shell.Reports.LoadReportJson(report.ToJsonString(), "report.json");
        OpenChanges(host.Window, host.Shell);
        Expander summary = host.Window.GetVisualDescendants().OfType<Expander>()
            .First(item => item.IsEffectivelyVisible);
        summary.IsExpanded = true;
        host.Render();
        Expander changes = Assert.Single(host.Window.GetVisualDescendants().OfType<Expander>(),
            item => item.IsEffectivelyVisible && item != summary);
        changes.IsExpanded = true;
        host.Render();
        Assert.Equal(2, host.Shell.Reports.LoadedReport.Mutations.Count);

        TextBlock notice = Assert.Single(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            item => item.IsEffectivelyVisible && item.Classes.Contains("hexInspectorNotice"));
        ScrollViewer? changesScroll = notice.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        if (changesScroll is not null)
        {
            notice.BringIntoView();
            host.Render();
        }
        Assert.True(notice.Bounds.Height >= notice.TextLayout.Height,
            $"Replay notice is clipped: {notice.Bounds.Height} < {notice.TextLayout.Height}");
        Assert.Equal(host.Shell.Reports.LoadedReport.HexDiff.AvailabilityDetail, notice.Text);
        if (changesScroll is not null)
        {
            Assert.True(BoundsIn(changesScroll, host.Window).Contains(BoundsIn(notice, host.Window)));
        }
        ListBox ranges = Assert.Single(host.Window.GetVisualDescendants().OfType<ListBox>(),
            item => item.Classes.Contains("reportHexDiffRanges"));
        ListBoxItem card = Assert.IsType<ListBoxItem>(ranges.ContainerFromIndex(0));
        ReportHexDiffRangeViewModel range = host.Shell.Reports.LoadedReport.HexDiff.SelectedRange!;
        foreach (string text in new[] { range.DisplayRange, host.Shell.Text.HexDiffWhyLabel, range.Reason,
            host.Shell.Text.ResultLabel, range.Result })
        {
            TextBlock label = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(), item => item.Text == text);
            Assert.True(BoundsIn(card, host.Window).Contains(BoundsIn(label, host.Window)));
            label.BringIntoView();
            host.Render();
            if (changesScroll is not null)
            {
                Assert.True(BoundsIn(changesScroll, host.Window).Contains(BoundsIn(label, host.Window)), text);
            }
        }
        TextBlock lastDetail = changes.GetVisualDescendants().OfType<TextBlock>()
            .Last(item => item.Text == host.Shell.Reports.LoadedReport.Mutations[^1].Meta);
        lastDetail.BringIntoView();
        host.Render();
        Assert.NotNull(changesScroll);
        Assert.True(changesScroll.Extent.Height > changesScroll.Viewport.Height);
        Assert.True(BoundsIn(changesScroll, host.Window).Contains(BoundsIn(lastDetail, host.Window)));
        Assert.True(ranges.Bounds.Height >= card.Bounds.Height ||
            ranges.GetVisualDescendants().OfType<ScrollViewer>().Any(scroll => scroll.Extent.Height > scroll.Viewport.Height));
    }

    /// <summary>Moving between persisted ranges clears stale bytes and scrolls the selected card into view.</summary>
    [AvaloniaFact]
    public async Task RangeKeysScrollAndClearMissingReplay()
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-range-keys");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1440, 900);
        host.Shell.Reports.LoadReportJson(CreateReplayableRangeReport(), "history.json");
        OpenChanges(host.Window, host.Shell);
        host.Render();
        ListBox ranges = Assert.Single(host.Window.GetVisualDescendants().OfType<ListBox>(),
            list => list.Classes.Contains("reportHexDiffRanges"));
        ScrollViewer scroll = Assert.Single(ranges.GetVisualDescendants().OfType<ScrollViewer>());
        HexViewportControl view = Assert.Single(host.Window.GetVisualDescendants().OfType<HexViewportControl>(), v => v.IsEffectivelyVisible);
        Assert.Equal(0x11, view.Snapshot!.Rows[0].Cells[0].PrimaryValue);
        Assert.True(ranges.ContainerFromIndex(0)!.Focus());
        host.Press(PhysicalKey.ArrowDown);
        Assert.Equal(1, ranges.SelectedIndex);
        Assert.Empty(view.Snapshot.Rows);
        Assert.Null(view.Snapshot.SelectedAddress);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible &&
            text.Classes.Contains("hexInspectorNotice") && text.Text == host.Shell.Reports.LoadedReport.HexDiff.SelectedRange!.ReplayCoverage);
        for (int i = 2; i < ranges.ItemCount; i++) { host.Press(PhysicalKey.ArrowDown); }
        Assert.Equal(ranges.ItemCount - 1, ranges.SelectedIndex);
        Assert.True(scroll.Offset.Y > 0);
        for (int i = ranges.ItemCount - 1; i > 0; i--) { host.Press(PhysicalKey.ArrowUp); }
        Assert.Equal(0, ranges.SelectedIndex);
        Assert.Equal(0, scroll.Offset.Y);
        Assert.Equal(0, view.Snapshot.SelectedAddress);
        Assert.Equal(0x11, view.Snapshot.Rows[0].Cells[0].PrimaryValue);
    }

    /// <summary>The range navigator reserves its scrollbar beside cards instead of covering them.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ChangedRangeCardsReserveAStableScrollbarGutter(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("report-changes-scroll-gutter");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(
            UiLaunchOptions.Empty,
            StartupTraceSession.Disabled,
            services,
            ShellPreferenceSnapshot.Default)
        {
            Width = 1440,
            Height = 900,
            WindowState = WindowState.Normal,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        window.Show();
        await AwaitHistoryReadyAsync(window);
        MainWindowViewModel shell = (MainWindowViewModel)window.DataContext!;
        try
        {
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.Reports.LoadReportJson(
                CreateReplayableRangeReport(),
                "report-changes-layout.json");
            OpenChanges(window, shell);
            Render();
            Assert.True(shell.Reports.LoadedReport.HexDiff.IsAvailable);
            shell.Reports.LoadedReport.HexDiff.ShowOriginalRows = true;
            Render();
            Assert.True(shell.Reports.LoadedReport.HexDiff.ViewportSnapshot.ShowComparisonRows);
            Assert.Contains(
                shell.Reports.LoadedReport.HexDiff.ViewportSnapshot.Rows,
                static row => row.HasComparison);

            ListBox ranges = Assert.Single(
                window.GetVisualDescendants().OfType<ListBox>(),
                item => item.Classes.Contains("reportHexDiffRanges"));
            ScrollViewer scroll = Assert.Single(ranges.GetVisualDescendants().OfType<ScrollViewer>());
            ScrollBar vertical = Assert.Single(
                scroll.GetVisualDescendants().OfType<ScrollBar>(),
                bar => bar.Orientation == Avalonia.Layout.Orientation.Vertical && bar.IsEffectivelyVisible);
            ListBoxItem first = ranges.GetVisualDescendants().OfType<ListBoxItem>().First(item => item.IsEffectivelyVisible);

            Assert.False(scroll.AllowAutoHide);
            Assert.InRange(vertical.Bounds.Width, 13.5, 14.5);
            Rect cardBounds = BoundsIn(first, ranges);
            Rect scrollbarBounds = BoundsIn(vertical, ranges);
            Assert.True(
                cardBounds.Right <= scrollbarBounds.Left - 4,
                $"Range card {cardBounds} overlaps the scrollbar gutter {scrollbarBounds}.");
            Assert.Equal(shell.Text.HexDiffRangeNavigatorTitle, AutomationProperties.GetName(ranges));

            string expectedStatus = shell.Text.Get("ReportHexDiffRangeReview");
            Label status = Assert.Single(
                first.GetVisualDescendants().OfType<Label>(),
                label => label.IsEffectivelyVisible && Equals(label.Content, expectedStatus));
            Assert.DoesNotContain(
                first.GetVisualDescendants().OfType<Label>(),
                label => label.IsEffectivelyVisible && Equals(label.Content, chinese ? "目前檢視" : "Viewing"));
            TextBlock range = Assert.Single(
                first.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Reports.LoadedReport.HexDiff.SelectedRange!.DisplayRange);
            TextBlock summary = Assert.Single(
                first.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Reports.LoadedReport.HexDiff.SelectedRange!.ChangedSummary);
            Rect statusBounds = BoundsIn(status, first);
            Rect summaryBounds = BoundsIn(summary, first);
            Rect rangeBounds = BoundsIn(range, first);
            Assert.InRange(Math.Min(summaryBounds.Top, statusBounds.Top), 8, 12);
            Assert.InRange(summaryBounds.Left, 14, 18);
            Assert.InRange(first.Bounds.Width - statusBounds.Right, 14, 18);
            Assert.InRange(Math.Abs(statusBounds.Center.Y - summaryBounds.Center.Y), 0, 1);
            Assert.Equal(FontWeight.SemiBold, summary.FontWeight);
            Assert.True(rangeBounds.Top >= summaryBounds.Bottom + 6);
            Assert.InRange(Math.Abs(rangeBounds.Left - summaryBounds.Left), 0, 1);
            TextBlock why = Assert.Single(first.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Text.HexDiffWhyLabel);
            TextBlock reason = Assert.Single(first.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Reports.LoadedReport.HexDiff.SelectedRange!.Reason);
            Rect whyBounds = BoundsIn(why, first);
            Rect reasonBounds = BoundsIn(reason, first);
            Assert.Equal(FontWeight.Normal, reason.FontWeight);
            Assert.True(reasonBounds.Top >= whyBounds.Bottom + 3);
            Assert.InRange(Math.Abs(reasonBounds.Left - summaryBounds.Left), 0, 1);
            const string metadata = "reported-output · diff-00000";
            Assert.DoesNotContain(first.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == metadata);
            StackPanel tooltipOwner = Assert.Single(first.GetVisualDescendants().OfType<StackPanel>(),
                panel => Equals(ToolTip.GetTip(panel), shell.Reports.LoadedReport.HexDiff.SelectedRange!.Tooltip));
            Assert.Contains(metadata, Assert.IsType<string>(ToolTip.GetTip(tooltipOwner)), StringComparison.Ordinal);
            Assert.Equal(PlacementMode.BottomEdgeAlignedRight, ToolTip.GetPlacement(tooltipOwner));
            Assert.Equal(shell.Reports.LoadedReport.HexDiff.SelectedRange!.AccessibleLabel, AutomationProperties.GetName(tooltipOwner));
            Assert.InRange(first.Bounds.Height - BoundsIn(tooltipOwner, first).Bottom, 8, 12);
            Assert.NotEqual(Assert.IsType<ISolidColorBrush>(summary.Foreground, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(range.Foreground, exactMatch: false).Color);
            Border rail = Assert.Single(first.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_SelectedRail");
            Assert.InRange(BoundsIn(rail, first).Left, 0, 2);
            Assert.InRange(rail.Bounds.Width, 2.5, 3.5);
            ListBoxItem second = ranges.GetVisualDescendants().OfType<ListBoxItem>()
                .Where(item => item.IsEffectivelyVisible).Skip(1).First();
            Assert.DoesNotContain(second.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Text.HexDiffWhyLabel);
            Assert.InRange(second.Bounds.Height, 76, 88);
            TextBlock tabHeader = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Text.ReportTabChanges &&
                    text.GetVisualAncestors().OfType<TabItem>().Any(item => item.IsSelected));
            Assert.Equal(FontWeight.SemiBold, tabHeader.FontWeight);

            SaveFrame(
                window,
                $"report-changes-1440x900-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}.png");
            if (!dark && !chinese)
            {
                shell.Reports.LoadReportJson(CreateReplayableCrcReport(), "report-crc-cause.json");
                OpenChanges(window, shell);
                Render();
                shell.Reports.LoadedReport.HexDiff.ShowOriginalRows = true;
                Render();
                Assert.True(shell.Reports.LoadedReport.HexDiff.IsAvailable,
                    shell.Reports.LoadedReport.HexDiff.AvailabilityDetail);
                Assert.True(shell.Reports.LoadedReport.HexDiff.ViewportSnapshot.ShowComparisonRows);
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.IsEffectivelyVisible && text.Text == "Expected: postbuild recalculated DLM CRC 0.");
                SaveFrame(window, "report-crc-cause-1440x900-light-en.png");
            }
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>Complete localized comparison labels keep a measured gap before the first byte.</summary>
    [AvaloniaTheory]
    [InlineData("original")]
    [InlineData("原始")]
    public void HexComparisonLabelKeepsMeasuredSpaceBeforeBytes(string comparisonLabel)
    {
        const long address = 0x1234_5678;
        var viewport = new HexViewportControl
        {
            ComparisonRowLabel = comparisonLabel,
            Snapshot = new HexViewportSnapshot(
                HexViewportCapabilityProfile.ReportDiff,
                "reported-output",
                documentLength: address + 1,
                startAddress: address,
                rows:
                [
                    new HexViewportRow(
                        address,
                        [new HexViewportCell(address, 0xAA, 0x55, HexViewportCellDecoration.DataChange)]),
                ],
                selectedAddress: null,
                showComparisonRows: true),
        };
        var window = new Window
        {
            Width = 900,
            Height = 120,
            Content = viewport,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Show();
        try
        {
            Render();
            Assert.True(viewport.TryGetCellBounds(address, out Rect firstByte));
            FontFamily fontFamily = Assert.IsType<FontFamily>(
                viewport.FindResource("NfcTechnicalFontFamily"),
                exactMatch: false);
            var label = new FormattedText(
                $"0x{address:X6}  {comparisonLabel}",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(fontFamily, FontStyle.Normal, FontWeight.SemiBold),
                13,
                Brushes.Black);

            Assert.True(
                firstByte.Left >= 12 + label.Width + 8,
                $"First byte starts at {firstByte.Left:0.##}, before the complete label ends at {12 + label.Width:0.##}.");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The session mismatch notice has three message lines (the facts line may wrap once) and keeps each byte quantity intact.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportSessionMismatchKeepsThreeLinesAndWholeUnits(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-mismatch-lines");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1180, 900, chinese: chinese);
        CompositionRunResult result = ShellViewModelTestData.CreateHistoricalReplaceInspectionResult();
        JsonNode root = JsonNode.Parse(CompositionRunReportJson.Serialize(result))!;
        root["RunId"] = "other-run";
        ReportReviewViewModel mismatch = ReportReviewViewModel.FromJsonCancellable(root.ToJsonString(), "mismatch.json", null,
            result.InspectionSnapshot, chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English,
            TestContext.Current.CancellationToken);
        host.Shell.Reports.PublishGeneratedReport(mismatch, root.ToJsonString(), "Build", show: false);
        OpenChanges(host.Window, host.Shell);
        host.Render();
        TextBlock notice = Assert.Single(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            item => item.IsEffectivelyVisible && item.Text == host.Shell.Reports.LoadedReport.HexDiff.AvailabilitySummary);
        Assert.Equal(mismatch.HexDiff.AvailabilitySummary, notice.Text);
        SaveFrame(host.Window, $"report-session-mismatch-{(chinese ? "zh" : "en")}.png");
        Assert.Equal(3, notice.Text!.Split((char)10).Length);
        Assert.InRange(notice.TextLayout.TextLines.Count, 3, 4);
        if (chinese)
        {
            Assert.Equal(2, notice.Text!.Split("262144\u00a0位\u2060元\u2060組", StringSplitOptions.None).Length - 1);
        }
    }

    private static void OpenChanges(Window window, MainWindowViewModel shell)
    {
        shell.Reports.ShowReportCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        TabControl tabs = Assert.Single(
            window.GetVisualDescendants().OfType<TabControl>(),
            item => item.Classes.Contains("reportTabs"));
        tabs.SelectedItem = Assert.Single(
            tabs.Items.OfType<TabItem>(),
            item => Equals(item.Header, shell.Text.ReportTabChanges));
        Dispatcher.UIThread.RunJobs();
    }

    private static string CreateReplayableRangeReport()
    {
        JsonNode root = JsonNode.Parse(ReportJsonSamples.ReplaceWithManyOutputDifferences(
            count: 14,
            sectionCount: 1,
            reviewEvery: 7))!;
        JsonNode difference = root["OutputDifferences"]!.AsArray()[0]!;
        difference["Explanation"] = null;
        byte[] before = new byte[48];
        byte[] after = new byte[48];
        after[0] = 0x11;
        after[1] = 0x22;
        after[2] = 0x33;
        after[3] = 0x44;
        difference["BeforeSha256"] = TestSha256.Compute(before.AsSpan(0, 4));
        difference["AfterSha256"] = TestSha256.Compute(after.AsSpan(0, 4));
        difference["Replay"] = new JsonObject
        {
            ["Range"] = new JsonObject
            {
                ["Start"] = 0,
                ["EndExclusive"] = before.Length,
                ["Length"] = before.Length,
            },
            ["BeforeBytes"] = Convert.ToBase64String(before),
            ["AfterBytes"] = Convert.ToBase64String(after),
            ["BeforeSha256"] = TestSha256.Compute(before),
            ["AfterSha256"] = TestSha256.Compute(after),
        };
        return root.ToJsonString();
    }

    private static string CreateReplayableCrcReport()
    {
        JsonNode root = JsonNode.Parse(ReportJsonSamples.ReplaceWithAcceptedOutputDifferences())!;
        root["Output"]!["Size"] = 256;
        JsonNode difference = root["OutputDifferences"]![0]!;
        byte[] before = new byte[64];
        byte[] after = new byte[64];
        new byte[] { 0xAA, 0xBB, 0xCC, 0xDD }.CopyTo(before, 28);
        new byte[] { 0x11, 0x22, 0x33, 0x44 }.CopyTo(after, 28);
        difference["BeforeSha256"] = TestSha256.Compute(before.AsSpan(28, 4));
        difference["AfterSha256"] = TestSha256.Compute(after.AsSpan(28, 4));
        difference["Replay"] = new JsonObject
        {
            ["Range"] = new JsonObject { ["Start"] = 0, ["EndExclusive"] = 64, ["Length"] = 64 },
            ["BeforeBytes"] = Convert.ToBase64String(before),
            ["AfterBytes"] = Convert.ToBase64String(after),
            ["BeforeSha256"] = TestSha256.Compute(before),
            ["AfterSha256"] = TestSha256.Compute(after),
        };
        return root.ToJsonString();
    }

    private static Rect BoundsIn(Control control, Visual ancestor)
    {
        return new Rect(Assert.IsType<Point>(control.TranslatePoint(default, ancestor)), control.Bounds.Size);
    }

    private static void SaveFrame(Window window, string fileName)
    {
        string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return;
        }

        _ = Directory.CreateDirectory(outputDirectory);
        using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        frame.SavePng(Path.Combine(outputDirectory, fileName));
    }

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
