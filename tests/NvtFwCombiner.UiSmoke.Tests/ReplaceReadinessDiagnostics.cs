// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Prints existing Replace refusal evidence without preparing or retrying a session.</summary>
internal static class ReplaceReadinessDiagnostics
{
    internal static void Write(MainWindowViewModel shell)
    {
        ReplacePresentationViewModel replace = shell.Replace;
        OutputLayoutPanelModel? model = replace.OutputLayout.Current.Panel;
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Replace: IC={shell.WorkflowSession.SelectedIc}; mode={replace.SelectedReplaceMode}; " +
            $"acceptedSession={replace.CaptureRunContext(replace.SelectedReplaceMode).AcceptedSession is not null}");
        TestContext.Current.TestOutputHelper?.WriteLine($"Notice: {model?.Notice?.ToString() ?? "<none>"}");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Base inspection: {replace.ReplaceBaseSlot.InputInspectionStatus}");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Inspection: {replace.Inspection.State}; {replace.Inspection.Loading.Detail}");
        foreach (CompositionIssue issue in replace.ReplaceBaseSlot.CurrentInspectionProjection?.AuthoringCompilationIssues ?? [])
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"Base compilation: {issue.Code}: {issue.Message}");
        }
        CapabilityActionAvailability availability = replace.BuildAvailability;
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Build: available={availability.IsAvailable}; blockers={availability.Blockers.Count}");
        foreach (CapabilityActionBlocker blocker in availability.Blockers)
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"Build blocker: {blocker.Code}: {blocker.Message}");
        }
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Bank: {model?.Bank?.ToString() ?? "<none>"}; laneLinks={model?.LaneLinks.Count}; lanes={replace.CtrlRamFocusLanes.Count}");
        foreach (MemoryFocusLaneViewModel lane in replace.CtrlRamFocusLanes)
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"Lane: {lane.Title}; ranges={lane.Ranges.Count}");
        }
    }
}
