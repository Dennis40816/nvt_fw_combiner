// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>A Customized Merge source row shows the footer its file carries and leaves the file bytes alone.</summary>
public sealed class CustomizedMergeInputFooterTests
{
    private static readonly byte[] Flagged = ChecksumFooter.AppendTo([0x10, 0x11, 0x12, 0x13]);

    /// <summary>The four fields show at the narrowest and default widths, and Build copies the file with its footer.</summary>
    [AvaloniaTheory]
    [InlineData(940, false)]
    [InlineData(1280, true)]
    public async Task SourceRowShowsTheFooterAndBuildCopiesTheFile(int width, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-customized-merge-footer");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width: width, dark: dark);
        GeneralMergeMappingViewModel row = await SelectFooterFileAsync(host, workspace);

        Assert.Equal(["0x0 checksum32", "2026-12-11", "15:30:00", "0xBAFFFFFF"], row.FooterFacts.Select(static fact => fact.Value));
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => ReferenceEquals(card.DataContext, row));
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "2026-12-11");
        // The taller card must not push the Browse and Clear actions onto the address fields.
        Control actions = Assert.Single(card.GetVisualDescendants().OfType<StackPanel>(), static panel => panel.Name == "SlotActions");
        TextBox[] addresses = [.. card.GetVisualDescendants().OfType<TextBox>().Where(static box => box.IsEffectivelyVisible)];
        Assert.Equal(3, addresses.Length);
        Assert.All(addresses, box => Assert.False(BoundsIn(box, card).Intersects(BoundsIn(actions, card))));

        Assert.True(host.Shell.Merge.CanBuildMerge);
        string output = workspace.PathFor("output.bin");
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        // The detected footer must not turn an output footer on: nothing is offered as a base footer or appended.
        Assert.False(host.Shell.OutputDelivery.VendorOptions.ShowsBaseFooter);
        Assert.Null(host.Shell.OutputDelivery.VendorOptions.EffectiveFooter);
        await host.Shell.ConfirmLooseBuildAsync(output);
        byte[] built = await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken);
        Assert.Equal(0x40000, built.Length);
        Assert.Equal(Flagged, built[0x7000..(0x7000 + Flagged.Length)]);
    }

    /// <summary>The fields follow the current file, IC and language, and a wrong value shows and refuses nothing.</summary>
    [AvaloniaFact]
    public async Task FooterFieldsFollowTheFileTheIcAndTheLanguage()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-customized-merge-footer-changes");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        GeneralMergeMappingViewModel row = await SelectFooterFileAsync(host, workspace);
        string flaggedPath = row.FilePath!;

        host.Shell.SelectedLanguage = "Traditional Chinese";
        await host.SettleAsync();
        Assert.Equal(ShellTextResources.For(ShellLanguage.ChineseTraditional).FirmwareFooterDateLabel, row.FooterFacts[1].Label);

        host.Shell.WorkflowSession.SelectedIc = "NT51929";
        await host.SettleAsync();
        Assert.Equal("NT51929", row.Footer?.IcId);

        // NT51925 publishes no Customized Merge, so the page leaves that mode and shows no source row.
        host.Shell.WorkflowSession.SelectedIc = "NT51925";
        await host.SettleAsync();
        Assert.NotEqual(ExperienceIds.GeneralMerge, host.Shell.Merge.SelectedMergeMode);

        // Back in Customized Merge, a retained file is judged under the new IC without being selected again.
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        await host.SettleAsync();
        row = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        Assert.Equal(flaggedPath, row.FilePath);
        Assert.Equal("NT51926", row.Footer?.IcId);

        byte[] wrong = (byte[])Flagged.Clone();
        wrong[^8] ^= 1;
        await SelectAsync(host, row, workspace.Write("wrong.bin", wrong));
        Assert.False(row.HasFooterFacts);
        Assert.True(host.Shell.Merge.CanBuildMerge);

        await SelectAsync(host, row, flaggedPath);
        Assert.True(row.HasFooterFacts);
        await SelectAsync(host, row, workspace.Write("plain.bin", new byte[Flagged.Length]));
        Assert.False(row.HasFooterFacts);
    }

    private static async Task<GeneralMergeMappingViewModel> SelectFooterFileAsync(
        MergeOutputLayoutTestHost host, TempWorkspace workspace)
    {
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.Merge.GeneralMergeOutputLength = "0x40000";
        host.Shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        GeneralMergeMappingViewModel row = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        // The range fields appear only after a file is chosen, and the file is read once the ranges are valid.
        await SelectAsync(host, row, workspace.Write("footer.bin", Flagged));
        Assert.False(row.HasFooterFacts);
        row.TargetStartAddress = "0x7000";
        row.Length = "0x14";
        await host.SettleAsync();
        return row;
    }

    private static Rect BoundsIn(Control control, Visual ancestor)
    {
        return new Rect(control.TranslatePoint(default, ancestor)!.Value, control.Bounds.Size);
    }

    private static async Task SelectAsync(MergeOutputLayoutTestHost host, GeneralMergeMappingViewModel row, string path)
    {
        await host.Shell.WorkflowSession.SetSlotFileAsync(row.MappingId, path, TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }
}
