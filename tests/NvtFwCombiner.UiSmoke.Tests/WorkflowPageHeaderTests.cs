using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the common header through both production workflow pages.</summary>
public sealed class WorkflowPageHeaderTests
{
    /// <summary>Both workflows share width, centring, responsive placement and accessible mode labels.</summary>
    [AvaloniaTheory]
    [InlineData(false, 1080, false)]
    [InlineData(true, 1080, false)]
    [InlineData(false, 1920, false)]
    [InlineData(true, 1920, false)]
    [InlineData(false, 1080, true)]
    [InlineData(true, 1080, true)]
    [InlineData(false, 1920, true)]
    [InlineData(true, 1920, true)]
    public async Task BothPagesUseTheSameModeGeometry(bool replace, int width, bool darkChinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("workflow-header-geometry");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, 900, darkChinese, darkChinese);
        host.Window.WindowState = WindowState.Normal;
        if (replace)
        {
            host.Shell.ShowReplaceCommand.Execute(null);
            host.Shell.WorkflowSession.SelectedIc = "NT51929";
        }
        host.Render();
        WorkflowPageHeader header = Assert.Single(host.Window.GetVisualDescendants().OfType<WorkflowPageHeader>(),
            control => control.IsEffectivelyVisible);
        Assert.Equal(replace ? "ReplacePageHeader" : "MergePageHeader", header.Name);
        ComboBox selector = header.FindControl<ComboBox>("ModeSelector")!;
        Grid actions = header.FindControl<Grid>("HeaderActions")!;
        StackPanel title = Assert.Single(header.GetVisualDescendants().OfType<StackPanel>(),
            control => control.Classes.Contains("workflowHeaderTitle"));
        Assert.Equal(158, selector.Bounds.Width);
        Assert.Equal(VerticalAlignment.Center, actions.VerticalAlignment);
        Assert.Equal(host.Shell.Text.ModeLabel, AutomationProperties.GetName(selector));
        Assert.Same(replace ? host.Shell.Replace : host.Shell.Merge, selector.DataContext);
        Assert.Equal(replace, header.Actions is not null);
        if (!replace)
        {
            StackPanel modeField = selector.GetVisualAncestors().OfType<StackPanel>().First();
            Assert.Equal(host.Shell.Text.MergeModeTooltip, ToolTip.GetTip(modeField));
        }
        if (width == 1080)
        {
            Assert.InRange(header.Bounds.Width, 1, 700);
            Assert.True(host.Bounds(actions).Top >= host.Bounds(title).Bottom + 11.5);
            Assert.InRange(Math.Abs(host.Bounds(actions).Right - host.Bounds(header).Right), 0, 0.5);
        }
        else
        {
            Assert.True(header.Bounds.Width > 700);
            Assert.True(host.Bounds(actions).Left >= host.Bounds(title).Right);
            Assert.InRange(Math.Abs(host.Bounds(actions).Center.Y - host.Bounds(title).Center.Y), 0, 0.5);
        }
        host.Capture($"workflow-header-{(replace ? "replace" : "merge")}-{width}-{(darkChinese ? "dark-zh" : "light-en")}");
        // Display-only synthetic states exercise the same trio on both real pages, including unavailable.
        foreach ((bool available, CapabilityEvidenceStatus evidence, string state) in new[]
        {
            (true, CapabilityEvidenceStatus.DirectGolden, "success"),
            (true, CapabilityEvidenceStatus.ContractOnly, "review"),
            (false, CapabilityEvidenceStatus.Missing, "info"),
        })
        {
            CapabilityWorkflowReadiness readiness = new(available, available, evidence, "reason", "condition");
            WorkflowEvidenceBadge badge = WorkflowEvidenceBadge.From(readiness, host.Shell.Text);
            header.Evidence = badge;
            host.Render();
            AssertHeaderBadge(header, state, badge.Label, badge.Tooltip);
        }
    }

    /// <summary>Canonical Standard and AB evidence and Customized review update the same visible badge. NT51929 AB Merge carries its owner Golden again.</summary>
    [AvaloniaFact]
    public async Task SwitchingMergeModeUpdatesEvidenceAndRelocalizesIt()
    {
        using TempWorkspace workspace = TempWorkspace.Create("workflow-header-evidence");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        host.Render();
        AssertBadge(host, "success", "Golden verified");
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        host.Render();
        AssertBadge(host, "success", "Golden verified");
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Render();
        AssertBadge(host, "review", "Unverified");
        Assert.True(host.Shell.Merge.SelectedMergeWorkflowReadiness!.IsEvidencePending);
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        AssertBadge(host, "review", "未認證");
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        host.Shell.WorkflowSession.SelectedIc = "NT51928";
        host.Render();
        AssertBadge(host, "review", "未認證");
    }

    /// <summary>The common projection preserves all three typed states and the original localized explanation.</summary>
    [Theory]
    [InlineData(true, CapabilityEvidenceStatus.DirectGolden, "success")]
    [InlineData(true, CapabilityEvidenceStatus.ContractOnly, "review")]
    [InlineData(false, CapabilityEvidenceStatus.Missing, "info")]
    public void EvidenceProjectionUsesTypedReadiness(bool available, CapabilityEvidenceStatus evidence, string state)
    {
        CapabilityWorkflowReadiness readiness = new(available, available, evidence, "reason", "condition");
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            ShellTextResources text = ShellTextResources.For(language);
            WorkflowEvidenceBadge badge = WorkflowEvidenceBadge.From(readiness, text);
            Assert.Equal(text.GetWorkflowEvidenceLabel(readiness), badge.Label);
            Assert.Equal(text.GetWorkflowEvidenceTooltip(readiness), badge.Tooltip);
            Assert.Equal(state == "success", badge.IsGoldenVerified);
            Assert.Equal(state == "review", badge.IsReview);
            Assert.Equal(state == "info", badge.IsUnavailable);
            Assert.Equal(new WorkflowEvidenceBadge(string.Empty, string.Empty, false, false, false),
                WorkflowEvidenceBadge.From(null, text));
        }
    }

    private static void AssertBadge(MergeOutputLayoutTestHost host, string state, string label)
    {
        WorkflowPageHeader header = Assert.Single(host.Window.GetVisualDescendants().OfType<WorkflowPageHeader>(),
            control => control.IsEffectivelyVisible);
        AssertHeaderBadge(header, state, label, host.Shell.Merge.ModeEvidence.Tooltip);
    }

    private static void AssertHeaderBadge(WorkflowPageHeader header, string state, string label, string tooltip)
    {
        Label[] badges = [.. header.GetVisualDescendants().OfType<Label>()
            .Where(control => control.Classes.Contains("reportBadge"))];
        Assert.Equal(3, badges.Length);
        Label visible = Assert.Single(badges, static control => control.IsEffectivelyVisible);
        Assert.Equal(new[] { "compactBadge", "neutralBadge", "reportBadge", state }, visible.Classes);
        Assert.Equal(label, visible.Content);
        Assert.Equal(tooltip, ToolTip.GetTip(visible));
    }
}
