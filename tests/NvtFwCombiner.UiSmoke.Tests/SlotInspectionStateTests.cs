// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>One slot holds one inspection state; no part of an earlier state survives a transition.</summary>
public sealed class SlotInspectionStateTests
{
    /// <summary>Every state without a verdict drops the severity and all three issue groups of the previous verdict.</summary>
    [Theory]
    [InlineData("pending", nameof(FirmwareSlotSemanticState.Checking))]
    [InlineData("base", nameof(FirmwareSlotSemanticState.Inspected))]
    [InlineData("clear", nameof(FirmwareSlotSemanticState.Checking))]
    public void LeavingACompletedInspectionDropsItsVerdictAndIssues(string transition, string expectedState)
    {
        FirmwareSlotViewModel slot = BlockedSlot();
        Assert.True(slot.BlocksBuild);
        Assert.True(slot.IsInputUnread);

        switch (transition)
        {
            case "pending":
                slot.SetInputInspectionPending("Checking file");
                break;
            case "base":
                slot.SetBaseDiscoveryInspected("Base found");
                break;
            default:
                slot.ClearInputInspection();
                break;
        }

        Assert.Equal(expectedState, slot.SemanticState.ToString());
        Assert.Null(slot.InputInspectionSeverity);
        Assert.False(slot.BlocksBuild);
        Assert.Null(slot.IssueCard);
        AssertNoIssues(slot);
        Assert.Equal(transition == "pending", slot.IsInputInspectionPending);
        Assert.Equal(transition == "base", slot.IsBaseDiscoveryInspected);
        Assert.Equal(transition != "clear", slot.HasInputInspectionStatus);
    }

    /// <summary>A second verdict replaces the whole first one, including the groups it does not supply.</summary>
    [Fact]
    public void NewVerdictDoesNotInheritEarlierIssues()
    {
        FirmwareSlotViewModel slot = BlockedSlot();

        slot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Verified");

        Assert.True(slot.IsSemanticStateVerified);
        Assert.Equal("Verified", slot.SemanticStateDetail);
        AssertNoIssues(slot);
    }

    /// <summary>A new path drops facts of the old file, while the verdict stays until its owner replaces it.</summary>
    [Fact]
    public void PathChangeDropsIssuesButKeepsTheVerdict()
    {
        FirmwareSlotViewModel slot = BlockedSlot();

        slot.FilePath = @"C:\firmware\other.bin";

        Assert.True(slot.BlocksBuild);
        Assert.Equal("Old diagnostic", slot.InputInspectionStatus);
        AssertNoIssues(slot);
    }

    /// <summary>A new path keeps a state that has no verdict yet; only its owner moves it on.</summary>
    [Theory]
    [InlineData(true, nameof(FirmwareSlotSemanticState.Checking))]
    [InlineData(false, nameof(FirmwareSlotSemanticState.Inspected))]
    public void PathChangeKeepsAStateWithoutAVerdict(bool pending, string expectedState)
    {
        FirmwareSlotViewModel slot = BlockedSlot();
        if (pending)
        {
            slot.SetInputInspectionPending("Checking file");
        }
        else
        {
            slot.SetBaseDiscoveryInspected("Base found");
        }

        slot.FilePath = @"C:\firmware\other.bin";

        Assert.Equal(expectedState, slot.SemanticState.ToString());
        Assert.Equal(pending ? "Checking file" : "Base found", slot.InputInspectionStatus);
        AssertNoIssues(slot);
    }

    /// <summary>Base discovery is never a passed inspection, in either language, and its text follows the language.</summary>
    [Fact]
    public void BaseDiscoveryIsNotAPassAndFollowsTheLanguage()
    {
        ShellTextResources english = ShellTextResources.For(ShellLanguage.English);
        ShellTextResources chinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        FirmwareSlotViewModel slot = BlockedSlot();
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Verified");
        slot.SetBaseDiscoveryInspected(english.CtrlRamBaseInspectedDetail);

        foreach (ShellTextResources text in new[] { english, chinese })
        {
            slot.ApplyExperienceText(text);
            Assert.True(slot.IsSemanticStateInspected);
            Assert.False(slot.IsInputInspectionValid);
            Assert.False(slot.IsSemanticStateVerified);
            Assert.Equal(text.CtrlRamBaseInspectedLabel, slot.SemanticStateLabel);
            Assert.Equal(text.CtrlRamBaseInspectedDetail, slot.SemanticStateDetail);
        }
    }

    /// <summary>A typed verdict keeps its status across a language switch, so its text can be projected again.</summary>
    [Fact]
    public void TypedVerdictIsProjectedAgainAfterALanguageSwitch()
    {
        ShellTextResources chinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            "input.source-view.incomplete", AuthoringSlotLifecycle.Error, 262143, 262144), chinese: false);

        slot.ApplyExperienceText(chinese);
        AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(slot.InputIssueStatus);
        FirmwareInspectionProjection.ApplyInputSlotInspection(slot, status, chinese);

        Assert.True(slot.IsInputInspectionBlocking);
        Assert.Same(status, slot.InputIssueStatus);
        Assert.Equal(chinese.GetInputSlotInspectionStatus(status), slot.InputInspectionStatus);
    }

    private static FirmwareSlotViewModel BlockedSlot()
    {
        var slot = new FirmwareSlotViewModel("source", "Base firmware", "Select source", FirmwareSlotKind.Base)
        {
            FilePath = @"C:\firmware\synthetic-input.bin",
        };
        slot.SetInputInspection(
            FirmwareInputInspectionSeverity.Blocking,
            "Old diagnostic",
            StandardMergeFeedbackTests.Status("input.source-view.incomplete", AuthoringSlotLifecycle.Error, 1, 2),
            MemoryInputAvailabilityIssue.InspectionFailed,
            [new CompositionIssue("synthetic.issue", "Old issue")]);
        Assert.NotNull(slot.InputIssueStatus);
        _ = Assert.Single(slot.InputAuthoringIssues);
        return slot;
    }

    private static void AssertNoIssues(FirmwareSlotViewModel slot)
    {
        Assert.Null(slot.InputIssueStatus);
        Assert.Null(slot.InspectedSlotId);
        Assert.Equal(MemoryInputAvailabilityIssue.None, slot.InputAvailabilityIssue);
        Assert.Empty(slot.InputAuthoringIssues);
    }
}
