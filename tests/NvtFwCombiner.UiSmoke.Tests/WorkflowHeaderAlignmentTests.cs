using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the approved header on real headless pages with empty synthetic inputs.</summary>
public sealed class WorkflowHeaderAlignmentTests
{
    private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };

    /// <summary>All page routes at wide and narrow widths in both supported languages.</summary>
    public static TheoryData<string, int, bool> Pages
    {
        get
        {
            TheoryData<string, int, bool> data = [];
            foreach (string mode in WorkflowPageModeCatalog.ForPage(ShellPage.Merge)
                .Concat(WorkflowPageModeCatalog.ForPage(ShellPage.Replace)))
            {
                foreach (int width in new[] { 1280, 1600, 980 })
                {
                    data.Add(mode, width, false);
                    data.Add(mode, width, true);
                }
            }
            return data;
        }
    }

    /// <summary>The selector stays at the input frame edge regardless of mode, evidence or language.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Pages))]
    public async Task ModeEndsAtInputFrameWithBadgeAndTargetsBeforeIt(string mode, int width, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("workflow-header-alignment");
        int height = width == 980 ? 720 : width == 1600 ? 900 : 800;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, height, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        bool replace = WorkflowPageModeCatalog.ForPage(ShellPage.Replace).Contains(mode);
        if (replace)
        {
            host.Shell.ShowReplaceCommand.Execute(null);
            // NT51926 admits General Replace; NT51929 only admits CtrlRAM Replace.
            host.Shell.WorkflowSession.SelectedIc = mode == ExperienceIds.GeneralReplace ? "NT51926" : "NT51929";
            host.Shell.Replace.SelectedReplaceMode = mode;
            Assert.Equal(mode, host.Shell.Replace.SelectedReplaceMode);
        }
        else
        {
            host.Shell.Merge.SelectedMergeMode = mode;
            Assert.Equal(mode, host.Shell.Merge.SelectedMergeMode);
        }
        host.Render();
        // Translate both corners so scaled template children (for example Viewbox icons) use window units.
        Rect Bounds(Control control)
        {
            return new(control.TranslatePoint(default, host.Window)!.Value,
                control.TranslatePoint(new Point(control.Bounds.Width, control.Bounds.Height), host.Window)!.Value);
        }
        WorkflowPageHeader header = Assert.Single(host.Window.GetVisualDescendants().OfType<WorkflowPageHeader>(),
            static control => control.IsEffectivelyVisible);
        Border frame = host.Window.GetVisualDescendants().OfType<Border>().First(control =>
            control.IsEffectivelyVisible && control.Classes.Contains("roomyPanel") &&
            ReferenceEquals(control.DataContext, replace ? host.Shell.Replace : host.Shell.Merge));
        ComboBox selector = header.FindControl<ComboBox>("ModeSelector")!;
        Label badge = Assert.Single(header.GetVisualDescendants().OfType<Label>(),
            static control => control.IsEffectivelyVisible && control.Classes.Contains("reportBadge"));
        Rect modeBounds = Bounds(selector);
        Rect frameBounds = Bounds(frame);
        string stem = $"header-{mode}-{width}x{height}-{(chinese ? "zh-tw" : "en")}";
        host.Capture(stem);
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            File.WriteAllText(Path.Combine(directory, stem + ".json"), JsonSerializer.Serialize(new
            {
                mode,
                width,
                chinese,
                ic = host.Shell.WorkflowSession.SelectedIc,
                modeBounds,
                frameBounds,
                badgeBounds = Bounds(badge),
                targetsBounds = header.Actions is null ? (Rect?)null : Bounds(header.Actions),
            }, s_jsonOptions));
        }
        Assert.InRange(Math.Abs(modeBounds.Right - frameBounds.Right), 0, 0.5);
        Assert.Equal(158, selector.Bounds.Width);
        AssertBefore(Bounds(badge), modeBounds);
        Assert.InRange(Math.Abs(Bounds(badge).Center.Y - modeBounds.Center.Y), 0, 0.5);
        if (replace)
        {
            Control targets = Assert.IsType<Control>(header.Actions, exactMatch: false);
            Button button = Assert.Single(targets.GetVisualDescendants().OfType<Button>());
            AssertBefore(Bounds(badge), Bounds(button));
            AssertBefore(Bounds(button), modeBounds);
            Assert.Same(host.Shell.Replace.ShowReplaceSelectionCommand, button.Command);
        }
        foreach (Control control in header.GetVisualDescendants().OfType<Control>()
            // A closed Popup retains placement bounds but paints no header content.
            .Where(static control => control is not Popup && control.IsEffectivelyVisible &&
                control.Bounds.Width > 0 && control.Bounds.Height > 0))
        {
            Rect bounds = Bounds(control);
            foreach (Control parent in control.GetVisualAncestors().OfType<Control>().TakeWhile(parent => parent != header)
                .Append(header))
            {
                Rect parentBounds = Bounds(parent);
                Assert.True(bounds.Left >= parentBounds.Left - 0.5 && bounds.Right <= parentBounds.Right + 0.5 &&
                    bounds.Top >= parentBounds.Top - 0.5 && bounds.Bottom <= parentBounds.Bottom + 0.5,
                    $"{control.GetType().Name} {control.Name} {bounds} exceeds {parent.GetType().Name} {parent.Name} {parentBounds}");
            }
            Assert.True(bounds.Left >= 0 && bounds.Right <= width && bounds.Top >= 0 && bounds.Bottom <= height);
        }
        // Different evidence widths must leave the selector at the same right anchor.
        foreach ((bool available, CapabilityEvidenceStatus evidence) in new[]
        {
            (true, CapabilityEvidenceStatus.DirectGolden),
            (true, CapabilityEvidenceStatus.ContractOnly),
            (false, CapabilityEvidenceStatus.Missing),
        })
        {
            header.Evidence = WorkflowEvidenceBadge.From(new(available, available, evidence, "reason", "condition"), host.Shell.Text);
            host.Render();
            Assert.InRange(Math.Abs(Bounds(selector).Right - frameBounds.Right), 0, 0.5);
            Label currentBadge = Assert.Single(header.GetVisualDescendants().OfType<Label>(),
                static control => control.IsEffectivelyVisible && control.Classes.Contains("reportBadge"));
            AssertBefore(Bounds(currentBadge), Bounds(selector));
        }
    }

    private static void AssertBefore(Rect left, Rect right)
    {
        Assert.True(left.Right <= right.Left + 0.5, $"{left} overlaps {right}");
        Assert.True(left.Top < right.Bottom && right.Top < left.Bottom, $"{left} and {right} are on different lines");
    }
}
