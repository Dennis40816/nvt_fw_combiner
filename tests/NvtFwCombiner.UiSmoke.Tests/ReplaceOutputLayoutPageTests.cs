// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The actual Replace page adopts complete typed displays across all context and interaction changes.</summary>
public sealed class ReplaceOutputLayoutPageTests
{
    /// <summary>Waiting notices retain the canonical reason and acquire no geometry during language changes.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.GeneralReplace)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task WaitingAndLanguageSwitchUseOneCompletePublication(string mode)
    {
        using var workspace = TempWorkspace.Create("replace-layout-waiting");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.Replace.SelectedReplaceMode = mode;
        host.Render();
        OutputLayoutPanelModel english = host.Model;
        Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, english);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, english.Notice!.Kind);
        Assert.Equal(Assert.Single(host.Shell.Replace.OutputLayout.Current.Rows).Detail, english.Notice.Reason);
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        Assert.Null(english.Bank);
        Assert.Empty(english.LaneLinks);

        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();

        Assert.NotSame(english, host.Model);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
        Assert.NotEqual(english.Notice.Reason, host.Model.Notice.Reason);
        Assert.Equal("輸出配置", host.Panel.FindControl<TextBlock>("LayoutTitle")!.Text);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
    }

    /// <summary>Loaded details and physical facts survive relocalization while a mode round trip replaces every display input.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task LoadedModeAndLanguageRoundTripNeverReusesAnotherModesDisplay(string mode)
    {
        using var workspace = TempWorkspace.Create("replace-layout-round-trip");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAsync(host, workspace, mode);
        OutputLayoutPanelModel loaded = host.Model;
        Assert.Null(loaded.Notice);
        Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, loaded);
        Assert.NotEmpty(loaded.Rows);
        MemoryCoverageSegmentViewModel selected = loaded.RowSegments.First(static segment => segment.IsSelectedForWrite && segment.IsPrimaryContent);
        host.AssertDetails(selected);
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.NotSame(loaded, host.Model);
        Assert.Equal(loaded.RowSegments.Select(OutputLayoutRowIdentity.For), host.Model.RowSegments.Select(OutputLayoutRowIdentity.For));
        Assert.NotEqual(loaded.SummaryText, host.Model.SummaryText);
        host.Shell.Replace.SelectedReplaceMode = mode == ExperienceIds.GeneralReplace ? ExperienceIds.CtrlRamReplace : ExperienceIds.GeneralReplace;
        await host.SettleAsync();
        Assert.NotSame(loaded, host.Model);
        Assert.Null(host.Model.Bank);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<CtrlRamZoomBar>(), static zoom => zoom.IsEffectivelyVisible);
        host.Shell.Replace.SelectedReplaceMode = mode;
        await host.SettleAsync();
        await ReplaceOutputLayoutScenarios.LoadAsync(host, workspace, mode);
        Assert.Null(host.Model.Notice);
        Assert.Equal(loaded.StartAddress, host.Model.StartAddress);
        Assert.Equal(loaded.EndAddress, host.Model.EndAddress);
        Assert.Equal(loaded.RowSegments.Select(OutputLayoutRowIdentity.For), host.Model.RowSegments.Select(OutputLayoutRowIdentity.For));
    }

    /// <summary>A rejected Reference drops geometry and uses Issues when available, otherwise its canonical notice.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.GeneralReplace)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BlockedInputDropsThePreviousRowsBankAndZoom(string mode)
    {
        using var workspace = TempWorkspace.Create("replace-layout-blocked");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAsync(host, workspace, mode);
        OutputLayoutPanelModel previous = host.Model;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("invalid-reference.bin", [0]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.NotSame(previous, host.Model);
        if (mode == ExperienceIds.CtrlRamReplace)
        {
            Assert.Equal(1, host.Shell.Replace.Issues.Projection.Model!.ErrorCount);
            Assert.Equal(1, host.Model.ErrorCount);
            Assert.Null(host.Model.Notice);
        }
        else if (host.Shell.Replace.GeneralReplaceAdmission is { IsAdmitted: false } admission)
        {
            Assert.Null(host.Shell.Replace.Issues.Projection.Model);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
            Assert.Equal(host.Shell.ReplaceBuildBlockerCard.AutomationText, host.Model.Notice.Reason);
            Assert.Equal(admission.Issues.Count, host.Model.ErrorCount);
        }
        else
        {
            Assert.Equal(Assert.Single(host.Shell.Replace.OutputLayout.Current.Rows).Detail, host.Model.Notice!.Reason);
            Assert.Equal(host.Shell.Replace.ReplaceBaseSlot.IsSemanticStateError ? 1 : 0, host.Model.ErrorCount);
        }
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutGroups")!.Children);
        Assert.Null(host.Model.Bank);
        Assert.Empty(host.Model.LaneLinks);
        Assert.False(host.Shell.Replace.CanBuildReplace);
        foreach (bool chinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Render();
            if (mode == ExperienceIds.CtrlRamReplace)
            {
                Assert.Equal(1, host.Shell.Replace.Issues.Projection.Model!.ErrorCount);
                Assert.Equal(1, host.Model.ErrorCount);
                Assert.Null(host.Model.Notice);
                Assert.Equal(host.Shell.Replace.ReplaceReadinessStatus, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            }
            else
            {
                Assert.Null(host.Shell.Replace.Issues.Projection.Model);
                Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
                Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.IsEffectivelyVisible && text.Text == host.Model.Notice.Reason);
            }
        }
    }

    /// <summary>General Replace has no Issues list, so an invalid Reference keeps its reason on the Base card.</summary>
    [AvaloniaFact]
    public async Task GeneralInvalidReferenceKeepsItsReasonOnTheBaseCard()
    {
        using var workspace = TempWorkspace.Create("replace-layout-general-invalid");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        FirmwareSlotViewModel reference = host.Shell.Replace.ReplaceBaseSlot;
        // A changed Reference is not read again. General Replace has no Issues list for it.
        reference.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "Reference changed while it was checked.",
            availabilityIssue: MemoryInputAvailabilityIssue.ContentChanged);
        host.Shell.Replace.RefreshReplaceMemoryMapState(refreshAuthoring: false);
        host.Render();
        Assert.Null(host.Shell.Replace.Issues.Projection.Model);
        FirmwareSlotCardAssertions.ReasonShown(host.Window, reference);
    }

    /// <summary>One completion publishes the trailing-byte warning and retains exact Reference geometry in either language.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TrailingReplacementWarningKeepsTheExactLayoutAndItsDiagnostic(bool chinese)
    {
        using var workspace = TempWorkspace.Create("replace-layout-blocked-replacement");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        host.Shell.WorkflowSession.SelectedNumber = "single";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "expected-output")),
            TestContext.Current.CancellationToken);
        await host.SettleAsync();
        FirmwareSlotViewModel input = Assert.Single(host.Shell.Replace.ReplaceSlots,
            static slot => slot.SlotId == "replace-ctrlram-nf");
        long limit = Assert.Single(input.CtrlRamDescriptionFacts!.Sections).MaximumLength;
        Assert.False(input.HasFile);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
        await host.Shell.WorkflowSession.SetSlotFileAsync(input.SlotId,
            CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "postbuild-nf-ctrlram")),
            TestContext.Current.CancellationToken);
        await host.SettleAsync();
        OutputLayoutPanelModel planned = host.Model;
        Assert.Null(planned.Notice);
        Assert.Equal("0x00000", planned.StartAddress);
        Assert.Equal("0x3FFFF", planned.EndAddress);
        string? reference = host.Shell.Replace.ReplaceBaseSlot.FilePath;
        Task inspection = host.Shell.WorkflowSession.SetSlotFileAsync(input.SlotId,
            workspace.Write("oversized-nf.bin", new byte[checked((int)limit + 1)]), TestContext.Current.CancellationToken);
        OutputLayoutPublication pending = host.Shell.Replace.OutputLayout.Current;
        List<OutputLayoutPublication> completions = [];
        host.Shell.Replace.OutputLayout.PropertyChanged += (_, args) =>
        {
            Assert.Equal(nameof(OutputLayoutPresentationViewModel.Current), args.PropertyName);
            completions.Add(host.Shell.Replace.OutputLayout.Current);
        };
        await inspection;
        await host.SettleAsync();
        OutputLayoutPublication completed = Assert.Single(completions);
        Assert.NotSame(pending, completed);
        Assert.Same(completed.Panel, host.Model);
        Assert.NotSame(planned, host.Model);
        Assert.Null(host.Model.Notice);
        Assert.Equal(planned.StartAddress, host.Model.StartAddress);
        Assert.Equal(planned.EndAddress, host.Model.EndAddress);
        Assert.Equal(planned.RowSegments.Select(static row => (row.AddressSpaceId, row.RangeStart, row.RangeEndExclusive)),
            host.Model.RowSegments.Select(static row => (row.AddressSpaceId, row.RangeStart, row.RangeEndExclusive)));
        Assert.Equal(reference, host.Shell.Replace.ReplaceBaseSlot.FilePath);
        FirmwareSlotViewModel warning = Assert.Single(host.Shell.Replace.ReplaceSlots, slot => slot.SlotId == input.SlotId);
        Assert.True(warning.IsInputInspectionWarning);
        Assert.Equal(0, host.Model.ErrorCount);
        Assert.Equal(1, host.Model.WarningCount);
        TextBlock issues = host.Panel.FindControl<TextBlock>("LayoutIssues")!;
        Assert.True(issues.IsEffectivelyVisible);
        Assert.Equal(chinese ? "1 則警告" : "1 warning", issues.Text);
        Assert.NotEmpty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        // The input card keeps the full sentence in its popup; the panel row only has to flag the range.
        Assert.NotNull(warning.IssueCard);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Classes.Contains("outputLayoutBadge") &&
                (text.Text == (chinese ? "警告" : "Warning")));
        Assert.True(host.Shell.Replace.CanBuildReplace);
    }

    /// <summary>Space and arrows retain focus on the rebuilt selected bank and preserve the accepted A-only write scope.</summary>
    [AvaloniaTheory]
    [InlineData(Key.Space, PhysicalKey.Space)]
    [InlineData(Key.Right, PhysicalKey.ArrowRight)]
    public async Task BankSwitchPublishesMatchingRowsLanesAndLabelsWithoutChangingWriteScope(Key key, PhysicalKey physicalKey)
    {
        using var workspace = TempWorkspace.Create("replace-layout-bank");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        OutputLayoutPanelModel bankA = host.Model;
        CtrlRamAuthoringDraftState? draft = host.Shell.Replace.CurrentCtrlRamDraft;
        AuthoringRevision revision = host.Shell.Replace.ReplaceInputAuthoringRevision;
        object? inspection = host.Shell.Replace.ReplaceBaseSlot.CurrentInspectionProjection;
        Assert.False(bankA.Bank!.IsViewingBankB);
        Assert.Equal("0x00000", bankA.StartAddress);
        RadioButton bankB = BankButton(host, "B");
        Assert.True(BankButton(host, key == Key.Space ? "B" : "A").Focus());
        host.Window.KeyPress(key, RawInputModifiers.None, physicalKey, key == Key.Space ? " " : null);
        host.Window.KeyRelease(key, RawInputModifiers.None, physicalKey, key == Key.Space ? " " : null);
        host.Render();
        RadioButton rebuiltB = BankButton(host, "B");
        Assert.NotSame(bankB, rebuiltB);
        Assert.True(rebuiltB.IsChecked);
        Assert.True(rebuiltB.IsFocused);
        Assert.Same(rebuiltB, host.Window.FocusManager!.GetFocusedElement());
        Assert.NotSame(bankA, host.Model);
        Assert.True(host.Model.Bank!.IsViewingBankB);
        Assert.Equal("0x40000", host.Model.StartAddress);
        Assert.Equal("0x7FFFF", host.Model.EndAddress);
        Assert.Equal(host.Shell.Replace.Text.FormatCtrlRamBankView(true, false), host.Model.Bank.BankBLabel);
        Assert.All(host.Model.RowSegments, static segment => Assert.True(segment.RangeStart >= 0x40000));
        Assert.All(host.Model.LaneLinks, static link => Assert.True(link.Lane.Start >= 0x40000));
        Assert.DoesNotContain(host.Model.RowSegments, static segment => segment.IsSelectedForWrite);
        Assert.Same(draft, host.Shell.Replace.CurrentCtrlRamDraft);
        Assert.Equal(revision, host.Shell.Replace.ReplaceInputAuthoringRevision);
        Assert.Same(inspection, host.Shell.Replace.ReplaceBaseSlot.CurrentInspectionProjection);
        Assert.True(host.Shell.Replace.IsCtrlRamBankASelected);
        Assert.True(host.Shell.Replace.CanBuildReplace);
        host.Window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        host.Window.KeyRelease(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
        host.Render();
        Assert.False(host.Model.Bank!.IsViewingBankB);
        Assert.True(BankButton(host, "A").IsChecked);
        Assert.True(BankButton(host, "A").IsFocused);
        Assert.Equal(bankA.StartAddress, host.Model.StartAddress);
        Assert.Equal(bankA.RowSegments.Select(OutputLayoutRowIdentity.For), host.Model.RowSegments.Select(OutputLayoutRowIdentity.For));
        host.Window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        host.Window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        host.Render();
        Assert.True(host.Model.Bank!.IsViewingBankB);
        Assert.True(BankButton(host, "B").IsFocused);
    }

    /// <summary>Inline zoom selects lane members while their host rows retain all details across language publication.</summary>
    [AvaloniaFact]
    public async Task ExpandedZoomUsesTheTypedLaneAndOriginalDetailedFacts()
    {
        using var workspace = TempWorkspace.Create("replace-layout-zoom");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadCtrlRamAsync();
        OutputLayoutLaneLink link = host.Model.LaneLinks[0];
        MemoryCoverageSegmentViewModel member = link.Lane.Ranges.First(range => OutputLayoutRowIdentity.For(range) == link.Row);
        host.Open(member);
        CtrlRamZoomBar zoom = Assert.Single(OutputLayoutPanelTestHost.Body(host.RowFor(member)).GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.Same(link.Lane, zoom.Lane);
        Assert.Equal(link.Lane.Start, zoom.Lane!.Start);
        Assert.Equal(link.Lane.EndExclusive, zoom.Lane.EndExclusive);
        Button target = Assert.Single(zoom.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "CtrlRamZoom.Slice.0");
        target.Command!.Execute(0);
        host.Render();
        Assert.Equal(0, zoom.SelectedIndex);
        MemoryCoverageSegmentViewModel selected = link.Lane.Ranges[0];
        Control details = OutputLayoutPanelTestHost.Body(host.RowFor(selected));
        Assert.True(details.IsVisible);
        Assert.Contains(details.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == selected.SourceLabel);
        Assert.DoesNotContain(zoom.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == selected.Detail);
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.DoesNotContain(host.Panel.GetVisualDescendants(), control => ReferenceEquals(control, zoom));
        Assert.All(host.Panel.GetVisualDescendants().OfType<CtrlRamZoomBar>(), current =>
        {
            Button row = current.GetVisualAncestors().OfType<StackPanel>()
                .Where(static stack => stack.Children.Count == 2 && stack.Children[0] is Button { DataContext: OutputLayoutPanelRow })
                .Select(static stack => (Button)stack.Children[0]).First();
            MemoryCoverageSegmentViewModel displayed = Assert.IsType<OutputLayoutPanelRow>(row.DataContext).Members[0];
            OutputLayoutLaneLink currentLink = host.Model.LaneLinks.First(item => ReferenceEquals(item.Lane, current.Lane));
            Assert.InRange(current.SelectedIndex, 0, currentLink.Lane.Ranges.Count - 1);
            Assert.Equal(OutputLayoutRowIdentity.For(displayed), OutputLayoutRowIdentity.For(currentLink.Lane.Ranges[current.SelectedIndex]));
        });
        Assert.Equal(link.Lane.Ranges.Select(OutputLayoutRowIdentity.For), host.Model.LaneLinks[0].Lane.Ranges.Select(OutputLayoutRowIdentity.For));
    }

    /// <summary>A transient blank IC selector retains the accepted bank, zoom and complete physical publication.</summary>
    [AvaloniaFact]
    public async Task EmptyIcSelectionKeepsEveryAcceptedDisplayPart()
    {
        using var workspace = TempWorkspace.Create("replace-layout-no-ic");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        OutputLayoutPanelModel previous = host.Model;
        host.Shell.WorkflowSession.SelectedIc = string.Empty;
        host.Render();
        Assert.Equal("NT51929", host.Shell.WorkflowSession.SelectedIc);
        Assert.Same(previous, host.Model);
        Assert.Null(host.Model.Notice);
        Assert.NotNull(host.Model.Bank);
        Assert.NotEmpty(host.Model.LaneLinks);
        Assert.NotEmpty(host.Panel.FindControl<Canvas>("LayoutBar")!.Children);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.ShowIssue");
    }

    /// <summary>Publication counts use the same typed input states as the loaded page, without multiplying output slices.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.GeneralReplace)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task LoadedCountsUseTheExistingInputFacts(string mode)
    {
        using var workspace = TempWorkspace.Create("replace-layout-counts");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAsync(host, workspace, mode);
        FirmwareSlotViewModel[] slots = mode == ExperienceIds.GeneralReplace
            ? [host.Shell.Replace.ReplaceBaseSlot] : [.. host.Shell.Replace.ReplaceSlots];
        Assert.Equal(slots.Count(static slot => slot.IsInputInspectionWarning), host.Model.WarningCount);
        Assert.Equal(slots.Count(static slot => slot.IsSemanticStateError), host.Model.ErrorCount);
        Assert.False(host.Model.CanRequestIssue);
    }

    /// <summary>Two mappings that overlap outside the base image block the page without breaking the panel.</summary>
    [AvaloniaFact]
    public async Task GeneralOverlapOutsideTheBaseImageShowsTheBlockedReason()
    {
        using var workspace = TempWorkspace.Create("replace-layout-outside-overlap");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Replace.AddGeneralReplaceMappingCommand.Execute(null);
        GeneralReplaceMappingViewModel second = host.Shell.Replace.GeneralReplaceMappings[1];
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("outside.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);

        host.Shell.Replace.GeneralReplaceMappings[0].TargetStartAddress = "0x50000";
        second.TargetStartAddress = "0x50000";
        await host.SettleAsync();

        IReadOnlyList<GeneralAuthoringAdmissionIssue> issues = host.Shell.Replace.GeneralReplaceAdmission!.Issues;
        GeneralAuthoringAdmissionIssue overlap = Assert.Single(issues,
            static issue => issue.Code == GeneralAuthoringIssueCodes.TargetIntersection);
        _ = Assert.NotNull(overlap.Intersection);
        Assert.Equal(host.Shell.Replace.GeneralReplaceMappings.Select(static mapping => mapping.MappingId).Order(StringComparer.Ordinal),
            overlap.MappingIds);
        Assert.Equal(overlap.MappingIds, issues.Where(static issue => issue.Code == GeneralAuthoringIssueCodes.TargetOutOfBounds)
            .SelectMany(static issue => issue.MappingIds).Order(StringComparer.Ordinal));
        Assert.False(host.Shell.Replace.CanBuildReplace);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
        Assert.Equal(issues.Count, host.Model.ErrorCount);
    }

    /// <summary>Finds one bank choice on the currently published panel.</summary>
    private static RadioButton BankButton(ReplaceOutputLayoutTestHost host, string bank)
    {
        return Assert.Single(host.Panel.GetVisualDescendants().OfType<RadioButton>(),
            button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Bank." + bank);
    }
}
