using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Customized Merge cards share mapping identities, layout colors and silent address formatting.</summary>
public sealed class CustomizedMergeMappingTests
{
    /// <summary>Card numbers follow their mappings on the bar and list, including visible four-byte writes.</summary>
    [AvaloniaTheory]
    [InlineData(960, false, false)]
    [InlineData(1280, true, true)]
    public async Task LayoutUsesMappingNumbersColorsAndVisibleTinyWrites(int width, bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-merge-layout");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, height: 1100, dark: dark, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadGeneralAsync(workspace);
        // Card order differs from address order, exposing accidental positional numbering.
        await AddSourceAsync(host, workspace, "second.bin", "0x9000");
        await AddSourceAsync(host, workspace, "third.bin", "0x8000");
        GeneralMergeMappingViewModel[] mappings = [.. host.Shell.Merge.GeneralMergeMappings];
        Assert.Equal(3, Rows(host).Length);
        foreach (FirmwareSlotCard card in Rows(host))
        {
            GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(card.DataContext);
            TextBlock index = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
                static text => text.Classes.Contains("mappingIndex"));
            Assert.Equal(mapping.Index.ToString(CultureInfo.InvariantCulture), index.Text);
        }

        OutputLayoutPanelRow[] written = [.. host.Model.Rows.Where(static row => row.Group == OutputLayoutGroupKind.Write)];
        Assert.Equal(3, written.Length);
        foreach (OutputLayoutPanelRow row in written)
        {
            GeneralMergeMappingViewModel mapping = Assert.Single(mappings,
                item => item.MappingId == Assert.Single(row.Members).SourceSlotId);
            Assert.Equal(mapping.Index.ToString(CultureInfo.InvariantCulture), row.PinLabel);
            Button disclosure = host.RowFor(row.Members[0]);
            string title = new SourceCardTextResources(host.Shell.Text.Language).Source(mapping.Index) + " · " + mapping.DisplayName;
            Assert.Contains(disclosure.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == title);
            Assert.Contains(disclosure.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == row.PinLabel);
            Assert.StartsWith(row.PinLabel + ". ", AutomationProperties.GetName(disclosure), StringComparison.Ordinal);
        }
        // Rows of collapsed groups have no visuals until their group is opened.
        foreach (Button group in host.Panel.GetVisualDescendants().OfType<Button>().Where(static button =>
            AutomationProperties.GetAutomationId(button)?.StartsWith("OutputLayout.Group.", StringComparison.Ordinal) == true).ToArray())
        {
            if (!OutputLayoutPanelTestHost.Body(group).IsVisible)
            {
                group.Command!.Execute(null);
            }
        }
        await host.SettleAsync();
        foreach (OutputLayoutPanelRow row in host.Model.Rows.Where(static row => row.Group != OutputLayoutGroupKind.Write))
        {
            Assert.Empty(row.PinLabel);
            Button disclosure = Assert.Single(host.Panel.GetVisualDescendants().OfType<Button>(),
                button => ReferenceEquals(button.DataContext, row));
            Border marker = Assert.Single(disclosure.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("outputLayoutPin"));
            Assert.Equal(0, marker.Opacity);
        }
        Canvas pins = host.Panel.FindControl<Canvas>("LayoutPins")!;
        Assert.NotEmpty(pins.Children);
        Assert.All(pins.Children, pin =>
        {
            OutputLayoutPanelRow[] rows = Assert.IsType<OutputLayoutPanelRow[]>(pin.DataContext);
            Assert.All(rows, static row => Assert.Equal(OutputLayoutGroupKind.Write, row.Group));
            int[] numbers = [.. rows.SelectMany(static row => row.Members)
                .Select(member => Assert.Single(mappings, mapping => mapping.MappingId == member.SourceSlotId).Index)
                .Distinct().Order()];
            string expectedLabel = numbers switch
            {
                [1] => "1",
                [2] => "2",
                [3] => "3",
                [1, 2] => "1–2",
                [1, 3] => "1, 3",
                [2, 3] => "2–3",
                [1, 2, 3] => "1–3",
                _ => throw new InvalidOperationException("Unexpected mapping marker members."),
            };
            Assert.Equal(expectedLabel, Assert.Single(pin.GetVisualDescendants().OfType<TextBlock>()).Text);
        });

        AssertTinyWrites(host, 3);
        string[] brushKeys = ["NfcMemoryDpFillBrush", "NfcMemoryTpFillBrush", "NfcMemoryLdcFillBrush"];
        foreach (GeneralMergeMappingViewModel mapping in mappings)
        {
            Assert.True(host.Window.TryFindResource(brushKeys[mapping.Index - 1], host.Window.ActualThemeVariant, out object? expected));
            Border[] fills = [.. host.Panel.GetVisualDescendants().OfType<Border>().Where(fill =>
                fill.Classes.Contains("memoryCoverageFill") &&
                fill.DataContext is MemoryCoverageSegmentViewModel segment && segment.SourceSlotId == mapping.MappingId)];
            Assert.True(fills.Length >= 2, "The mapping needs a bar block and a list swatch.");
            Assert.All(fills, fill => Assert.Equal(
                Assert.IsType<ISolidColorBrush>(expected, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(fill.Background, exactMatch: false).Color));
        }
        Assert.Equal(chinese ? "填充位元組" : "Fill byte", host.Shell.Text.OutputFillByteLabel);
        host.Capture($"customized-merge-cards-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");

        // A write at the right edge must remain visible and inside the bar after widening.
        mappings[1].TargetStartAddress = "0x3FFFC";
        await host.SettleAsync();
        AssertTinyWrites(host, 3);
    }

    /// <summary>Card addresses pad to output width, retain typed focused text and keep the same authored ranges.</summary>
    [AvaloniaTheory]
    [InlineData("0x10000", 5)]
    [InlineData("0x40000", 5)]
    [InlineData("0x100000", 6)]
    public async Task CardAddressesUseOutputWidthAndPadAfterFocusLeaves(string outputLength, int digits)
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-merge-address-width");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.GeneralMergeOutputLength = outputLength;
        await host.SettleAsync();
        FirmwareSlotCard card = Assert.Single(Rows(host));
        TextBox[] editors = Editors(card);
        Assert.Equal(3, editors.Length);
        Assert.All(editors, editor =>
        {
            Assert.Matches($"^0x[0-9A-F]{{{digits}}}$", editor.Text);
            Assert.Equal(FontWeight.Medium, editor.FontWeight);
        });
        TextBox[] initializer = [.. host.Window.GetVisualDescendants().OfType<TextBox>().Where(editor =>
            editor.IsEffectivelyVisible &&
            (AutomationProperties.GetName(editor) == host.Shell.Text.OutputLengthLabel ||
             AutomationProperties.GetName(editor) == host.Shell.Text.OutputFillByteLabel))];
        Assert.Equal(2, initializer.Length);
        Assert.All(initializer, static editor => Assert.Equal(FontWeight.Medium, editor.FontWeight));

        TextBox target = editors[1];
        Assert.True(target.Focus());
        target.Text = "0x8100";
        await host.SettleAsync();
        Assert.Equal("0x8100", target.Text);
        Assert.True(editors[0].Focus());
        await host.SettleAsync();
        Assert.Equal("0x" + "8100".PadLeft(digits, '0'), target.Text);
        editors[2].Text = "0x2";
        await host.SettleAsync();
        GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(card.DataContext);
        Assert.Equal("0x" + "8100".PadLeft(digits, '0'), mapping.TargetStartAddress);
        Assert.Equal("0x" + "2".PadLeft(digits, '0'), mapping.Length);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        GeneralMappingDraftRow authored = Assert.Single(draft.Mappings.Rows, item => item.MappingId == mapping.MappingId);
        Assert.Equal(new ByteRange(0x8100, 2), authored.TargetRange);
        Assert.Equal(new ByteRange(0, 2), authored.SourceRange);

        // A shorter output length also narrows addresses that were padded for the longer one.
        // The user edits the length in its own field, so no address input holds focus here.
        Assert.True(Assert.Single(initializer, editor =>
            AutomationProperties.GetName(editor) == host.Shell.Text.OutputLengthLabel).Focus());
        await host.SettleAsync();
        host.Shell.Merge.GeneralMergeOutputLength = "0x40000";
        await host.SettleAsync();
        Assert.All(Editors(card), static editor => Assert.Matches("^0x[0-9A-F]{5}$", editor.Text));
        Assert.Equal("0x08100", mapping.TargetStartAddress);
        Assert.Equal("0x00002", mapping.Length);
    }

    /// <summary>Leading-zero rewrites retain the check and publication; a real edit still starts a fresh check.</summary>
    [AvaloniaFact]
    public async Task ZeroPaddingKeepsTheExistingCheckAndRealEditsRestartIt()
    {
        using TempWorkspace workspace = TempWorkspace.Create("customized-merge-silent-padding");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        Assert.Equal("0x00000", mapping.SourceStartAddress);
        Assert.Equal("0x07000", mapping.TargetStartAddress);
        Assert.Equal("0x00004", mapping.Length);
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Task check = host.Shell.Merge.Inspection.ActiveTask;
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        OutputLayoutPublication publication = host.Shell.Merge.OutputLayout.Current;
        Action[] rewrites =
        [
            () => mapping.SourceStartAddress = "0x0",
            () => mapping.TargetStartAddress = "0x7000",
            () => mapping.Length = "0x4",
        ];
        foreach (Action rewrite in rewrites)
        {
            rewrite();
            Assert.Same(check, host.Shell.Merge.Inspection.ActiveTask);
            host.Render();
            Assert.Same(check, host.Shell.Merge.Inspection.ActiveTask);
            Assert.Same(draft, host.Shell.Merge.CurrentIssueSession!.DraftState);
            Assert.Same(publication, host.Shell.Merge.OutputLayout.Current);
            Assert.True(host.Shell.Merge.CanBuildMerge);
        }
        Assert.Equal("0x00000", mapping.SourceStartAddress);
        Assert.Equal("0x07000", mapping.TargetStartAddress);
        Assert.Equal("0x00004", mapping.Length);

        mapping.TargetStartAddress = "0x7100";
        Assert.NotSame(check, host.Shell.Merge.Inspection.ActiveTask);
        await host.SettleAsync();
        GeneralMergeDraftState edited = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        Assert.Equal(new ByteRange(0x7100, 4), Assert.Single(edited.Mappings.Rows).TargetRange);
        Assert.NotSame(publication, host.Shell.Merge.OutputLayout.Current);
    }

    private static void AssertTinyWrites(MergeOutputLayoutTestHost host, int count)
    {
        Canvas bar = host.Panel.FindControl<Canvas>("LayoutBar")!;
        Control[] blocks = [.. bar.Children.Where(static block =>
            block.DataContext is MemoryCoverageSegmentViewModel { IsSelectedForWrite: true })];
        Assert.Equal(count, blocks.Length);
        foreach (Control block in blocks)
        {
            Assert.True(block.Bounds.Width >= 4, $"A written block is {block.Bounds.Width} wide.");
            Assert.True(block.Bounds.Left >= 0);
            Assert.True(block.Bounds.Right <= bar.Bounds.Width + 0.5);
            Point centre = block.Bounds.Center;
            Assert.Same(block, bar.Children.Where(other => other.IsVisible && other.Bounds.Contains(centre))
                .OrderBy(static other => other.ZIndex).Last());
        }
    }

    private static async Task AddSourceAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace,
        string name, string target)
    {
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel mapping = host.Shell.Merge.GeneralMergeMappings[^1];
        mapping.TargetStartAddress = target;
        mapping.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write(name, [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }

    private static FirmwareSlotCard[] Rows(MergeOutputLayoutTestHost host)
    {
        return [.. host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(static row => row.IsEffectivelyVisible && row.DataContext is GeneralMergeMappingViewModel)];
    }

    private static TextBox[] Editors(FirmwareSlotCard row)
    {
        return [.. row.GetVisualDescendants().OfType<TextBox>()
            .Where(static editor => editor.IsEffectivelyVisible && editor.Classes.Contains("addressInput"))];
    }
}
