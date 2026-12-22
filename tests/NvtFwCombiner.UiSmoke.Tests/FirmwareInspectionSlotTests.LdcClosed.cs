// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks NT51951 LDC visibility through the production shell projection.</summary>
public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>The production Standard page offers an empty optional LDC slot before capacity discovery.</summary>
    [Fact]
    public void OptionalNt51951LdcIsOfferedOnStandardPage()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateProductViewModel();

        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51951";

        FirmwareSlotViewModel ldc = Assert.Single(viewModel.Merge.MergeSlots,
            static slot => slot.SlotId == CompositionSlotIds.MergeLdc);
        Assert.True(ldc.IsOptional);
        Assert.False(ldc.CanSelectFile);
        Assert.False(ldc.HasFile);
        Assert.Null(ldc.FilePath);
        Assert.Contains(viewModel.Merge.MergeSlots, static slot => slot.SlotId == CompositionSlotIds.MergeDp);
        Assert.Contains(viewModel.Merge.MergeSlots, static slot => slot.SlotId == CompositionSlotIds.MergeTp);
    }

    /// <summary>Neither bank route exposes an LDC replacement control while publication is closed.</summary>
    [Theory]
    [InlineData("single")]
    [InlineData("cascade")]
    public void ClosedNt51951LdcIsAbsentFromBankPage(string number)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateProductViewModel();

        viewModel.WorkflowSession.SelectedIc = "NT51951";
        viewModel.WorkflowSession.SelectedNumber = number;
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.DoesNotContain(viewModel.Replace.ReplaceSlots, static slot => slot.SlotId.Contains("ldc", StringComparison.Ordinal));
        Assert.Contains(viewModel.Replace.ReplaceSlots, static slot => slot.SlotId == CompositionSlotIds.ReplaceBase);
    }
}
