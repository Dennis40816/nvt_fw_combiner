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



    /// <summary>Card addresses pad to output width, retain typed focused text and keep the same authored ranges.</summary>
    [AvaloniaTheory]
    [InlineData("0x10000", 5)]
    [InlineData("0x40000", 5)]
    [InlineData("0x100000", 6)]
    public async Task CardAddressesUseOutputWidthAndPadAfterFocusLeaves(string outputLength, int digits)
    {
        using var workspace = TempWorkspace.Create("customized-merge-address-width");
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
        using var workspace = TempWorkspace.Create("customized-merge-silent-padding");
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
