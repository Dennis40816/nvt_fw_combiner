using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises ordinary Tab navigation across the restored Merge layout.</summary>
public sealed class MergeWorkspaceKeyboardTests
{
    /// <summary>Tab visits inputs, output layout, findings and the rail; Shift+Tab reverses that order.</summary>
    [AvaloniaTheory]
    [InlineData(1280)]
    [InlineData(960)]
    public async Task TabTraversesPageSectionsBeforeTheFloatingBuild(int width)
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-layout-tab");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, 800);
        await host.LoadStandardAsync();
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList list = view.FindControl<IssueList>("MergeIssues")!;
        list.Model = IssueListTestHost.Example();
        if (width < MergeWorkspace.NarrowBelowWidth)
        {
            view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!.IsChecked = true;
        }
        host.Render();
        ComboBox mode = Assert.Single(view.FindControl<Control>("MergePageHeader")!
            .GetVisualDescendants().OfType<ComboBox>());
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(mode.Focus(NavigationMethod.Tab));
        Assert.Equal(["inputs", "layout", "issues", "rail"], Traverse(host, build, reverse: false));
        Assert.Equal(["rail", "issues", "layout", "inputs"], Traverse(host, mode, reverse: true));
    }

    private static List<string> Traverse(MergeOutputLayoutTestHost host, Control destination, bool reverse)
    {
        List<string> sections = [];
        RecordSection();
        for (int attempt = 0; attempt < 150; attempt++)
        {
            RawInputModifiers modifiers = reverse ? RawInputModifiers.Shift : RawInputModifiers.None;
            host.Window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
            host.Window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
            host.Render();
            RecordSection();
            if (ReferenceEquals(destination, host.Window.FocusManager?.GetFocusedElement()))
            {
                return sections;
            }
        }
        Assert.Fail("Tab did not reach the expected page control.");
        return sections;

        void RecordSection()
        {
            if (host.Window.FocusManager?.GetFocusedElement() is not Control focused) { return; }
            Control[] controls = [focused, .. focused.GetVisualAncestors().OfType<Control>()];
            string? section = controls.Any(static control => control is BuildActions) ? "rail"
                : controls.Any(static control => control is IssueList or MergeIssueToggleButton) ? "issues"
                : controls.Any(static control => control is OutputLayoutPanel) ? "layout"
                : controls.Any(static control => control.Name == "MergeInputs") ? "inputs" : null;
            if (section is not null && (sections.Count == 0 || sections[^1] != section))
            {
                sections.Add(section);
            }
        }
    }
}
