using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>The shared parent opens its own children; Tab reaches each named child without stopping on labels.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SettingsParentsShareExpansionAndChildrenKeepKeyboardNavigation(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("settings-script-navigation");
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, new RecordingCatalog(), chinese: chinese);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        AssertSettingsGroups(host, chinese);
        RadioButton[] parents = [.. host.Window.GetVisualDescendants().OfType<RadioButton>()
            .Where(item => item.Classes.Contains("settingsParentItem"))];
        // The base has an inline Config parent and a flat Scripts destination, without a shared template.
        Assert.Equal(2, parents.Length);
        Assert.NotNull(parents[0].ContentTemplate);
        Assert.Same(parents[0].ContentTemplate, parents[1].ContentTemplate);
        Assert.Equal([SettingsSection.EventBufferFormat, SettingsSection.Scripts],
            parents.Select(parent => Assert.IsType<SettingsSection>(parent.CommandParameter)));
        Button[] children = VisibleChildren();
        foreach (Button child in children) { child.Classes.Add("reducedMotion"); }
        host.Render();
        Assert.Equal([vm.Text.Globals, vm.Text.Interpreters], children.Select(AutomationProperties.GetName));
        Assert.Contains("selected", children[0].Classes);
        Assert.DoesNotContain("selected", children[1].Classes);
        // A selected sub-item shows the accent fill and the left bar, so it differs from hover without colour.
        Assert.Equal([true, false], children.Select(static child => ChildMark(child).IsVisible));
        Assert.True(children[0].TryFindResource("NfcAccentSurfaceBrush", children[0].ActualThemeVariant, out object? selectedFill));
        Color selectedColor = Assert.IsType<SolidColorBrush>(selectedFill).Color;
        Assert.Equal([true, false], children.Select(child =>
            Assert.IsType<ISolidColorBrush>(XamlControlStyleContractTests.CoreButtonFrame(child).Background, exactMatch: false).Color == selectedColor));
        Border selected = XamlControlStyleContractTests.CoreButtonFrame(children[0]);
        // Core's borderless child frame starts 28 px right of the framed parent's text.
        double parentText = host.Bounds(Assert.Single(parents[1].GetVisualDescendants().OfType<TextBlock>())).X;
        Assert.Equal(parentText + 28, host.Bounds(ChildText(children[0])).X, 0.5);
        // The fill starts where the other sidebar rows start, and the bar sits on that edge.
        Assert.Equal(host.Bounds(parents[1]).X, host.Bounds(selected).X, 0.5);
        Assert.Equal(host.Bounds(selected).X, host.Bounds(ChildMark(children[0])).X, 0.5);
        Assert.Equal(2, ChildMark(children[0]).Bounds.Width);
        Assert.True(parents[1].Focus());
        Size resting = children[0].Bounds.Size;
        Point text = host.Bounds(ChildText(children[0])).Position;
        Press(Key.Tab, PhysicalKey.Tab);
        Assert.Same(children[0], host.Window.FocusManager.GetFocusedElement());
        // Core draws keyboard focus outside the flat frame without moving its text.
        Assert.Equal(new Thickness(0), selected.BorderThickness);
        Assert.NotNull(children[0].FocusAdorner);
        Assert.True(children[0].TryFindResource("Nvt.Focus.RingBrush", children[0].ActualThemeVariant, out object? ringBrush));
        Color ringColor = Assert.IsType<SolidColorBrush>(ringBrush).Color;
        Assert.Contains(host.Window.GetVisualDescendants().OfType<Control>(), control =>
            AdornerLayer.GetAdornedElement(control) is { } target && ReferenceEquals(target, children[0]) &&
            control.GetVisualDescendants().Prepend(control).OfType<Border>().Any(border =>
                border.BorderBrush is ISolidColorBrush brush && brush.Color == ringColor));
        Assert.Equal(resting, children[0].Bounds.Size);
        Assert.Equal(text, host.Bounds(ChildText(children[0])).Position);
        Press(Key.Tab, PhysicalKey.Tab);
        Assert.Same(children[1], host.Window.FocusManager.GetFocusedElement());
        Press(Key.Enter, PhysicalKey.Enter);
        await vm.LoadCommand.ExecutionTask!;
        host.Render();
        Assert.True(host.Shell.Settings.IsScriptSectionSelected);
        Assert.True(host.Shell.Settings.IsInterpretersSelected);
        Assert.False(host.Shell.Settings.IsScriptsSelected);
        Assert.Contains("selected", children[1].Classes);
        Assert.DoesNotContain("selected", children[0].Classes);
        Assert.Equal([false, true], children.Select(static child => ChildMark(child).IsVisible));

        parents[0].Command!.Execute(parents[0].CommandParameter);
        host.Render();
        Assert.False(host.Shell.Settings.IsScriptSectionSelected);
        Assert.True(host.Shell.Settings.IsConfigSelected);
        Assert.Equal([host.Shell.Text.EventBufferFormatTitle, host.Shell.Text.ToolchainTitle],
            VisibleChildren().Select(AutomationProperties.GetName));
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<ScriptInterpretersPage>(),
            page => page.IsEffectivelyVisible);
        RadioButton general = Assert.Single(host.Window.GetVisualDescendants().OfType<RadioButton>(),
            item => Equals(item.CommandParameter, SettingsSection.Overview));
        general.Command!.Execute(general.CommandParameter);
        host.Render();
        Assert.Empty(VisibleChildren());

        static Border ChildMark(Button child)
        {
            return Assert.Single(child.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("settingsChildMark"));
        }
        static TextBlock ChildText(Button child)
        {
            return Assert.Single(child.GetVisualDescendants().OfType<TextBlock>());
        }
        Button[] VisibleChildren()
        {
            return [.. host.Window.GetVisualDescendants().OfType<Button>()
                .Where(item => item.IsEffectivelyVisible && item.Classes.Contains("settingsChildItem"))];
        }
        void Press(Key key, PhysicalKey physical)
        {
            host.Window.KeyPress(key, RawInputModifiers.None, physical, null);
            host.Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            host.Render();
        }
    }

    /// <summary>Unknown versions are dashes; names and available versions remain exactly as supplied.</summary>
    [AvaloniaTheory]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    [InlineData(" ", "—")]
    [InlineData("custom-version", "custom-version")]
    public async Task InterpreterMetadataNeverInventsNamesOrVersions(string? version, string expected)
    {
        RecordingCatalog catalog = new()
        {
            Interpreters = System.Collections.Immutable.ImmutableArray.Create(new UserScriptInterpreter(
                new UserScriptInterpreterId("custom-python"), UserScriptLanguage.Python, "Custom Python", version)),
        };
        ScriptSettingsViewModel vm = Model(catalog);
        await vm.LoadCommand.ExecuteAsync(null);
        // The base's language summaries combine name and version and cannot expose an unknown-version cell.
        Assert.Equal(new ScriptInterpreterRowViewModel("Custom Python", expected), Assert.Single(vm.Interpreters));
        catalog.Interpreters = System.Collections.Immutable.ImmutableArray<UserScriptInterpreter>.Empty;
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Empty(vm.Interpreters);
    }

    private static readonly string[] ChineseGroups = ["程式", "建置", "關於"];
    private static readonly string[] EnglishGroups = ["App", "Build", "About"];

    private static void AssertSettingsGroups(MergeOutputLayoutTestHost host, bool chinese)
    {
        Border rail = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
            item => item.Name == "SettingsNavigationRail");
        TextBlock[] groups = [.. rail.GetVisualDescendants().OfType<TextBlock>()
            .Where(item => item.Classes.Contains("settingsGroupLabel"))];
        // The base has no group labels, so both text/order and focus assertions fail until the rail is grouped.
        Assert.Equal(chinese ? ChineseGroups : EnglishGroups, groups.Select(item => item.Text));
        Assert.All(groups, label =>
        {
            Assert.False(label.Focusable);
            Assert.False(KeyboardNavigation.GetIsTabStop(label));
            Assert.True(label.IsEffectivelyVisible);
        });
        RadioButton[] destinations = [.. rail.GetVisualDescendants().OfType<RadioButton>().Where(item => item.IsEffectivelyVisible)];
        SettingsSection[] expected = host.Shell.Settings.HasScripts
            ? [SettingsSection.Overview, SettingsSection.Preferences, SettingsSection.EventBufferFormat,
                SettingsSection.Scripts, SettingsSection.Version, SettingsSection.SupportMatrix]
            : [SettingsSection.Overview, SettingsSection.Preferences, SettingsSection.EventBufferFormat,
                SettingsSection.Version, SettingsSection.SupportMatrix];
        Assert.Equal(expected, destinations.Select(item => Assert.IsType<SettingsSection>(item.CommandParameter)));
        Assert.True(host.Bounds(groups[0]).Bottom <= host.Bounds(destinations[0]).Top);
        Assert.True(host.Bounds(destinations[1]).Bottom <= host.Bounds(groups[1]).Top);
        Assert.True(host.Bounds(groups[1]).Bottom <= host.Bounds(destinations[2]).Top);
        Assert.True(host.Bounds(destinations[^3]).Bottom <= host.Bounds(groups[2]).Top);
        Assert.True(host.Bounds(groups[2]).Bottom <= host.Bounds(destinations[^2]).Top);
        // The rail does not scroll, so the last row must end inside it, also at 980x640 with an open parent.
        Assert.True(host.Bounds(destinations[^1]).Bottom <= host.Bounds(rail).Bottom - rail.Padding.Bottom);
        // The base top-aligns the label and draws each icon from the top of its box, up to 3 off.
        Assert.All(destinations, destination =>
        {
            Avalonia.Controls.Shapes.Path icon = destination.GetVisualDescendants()
                .OfType<Avalonia.Controls.Shapes.Path>().First();
            TextBlock label = Assert.Single(destination.GetVisualDescendants().OfType<TextBlock>());
            Assert.InRange(Math.Abs(host.Bounds(icon).Center.Y - host.Bounds(label).Center.Y), 0, 1);
        });
    }

    private static void AssertScriptColumnsAligned(MergeOutputLayoutTestHost host, ScriptSettingsPage page, ScriptSettingsViewModel vm)
    {
        Grid header = page.FindControl<Grid>("ScriptTableHeader")!;
        foreach (ScriptGlobalRowViewModel row in vm.Rows)
        {
            TextBox timeout = Assert.Single(page.GetVisualDescendants().OfType<TextBox>(),
                box => ReferenceEquals(box.DataContext, row));
            Grid grid = timeout.GetVisualAncestors().OfType<Grid>().First();
            // Default ListBoxItem inset/margin shifts every body column away from its header.
            foreach (int column in new[] { 2, 3, 4 })
            {
                TextBlock heading = Assert.Single(header.Children.OfType<TextBlock>(), child => Grid.GetColumn(child) == column);
                Control cell = Assert.Single(grid.Children, child => Grid.GetColumn(child) == column);
                Assert.InRange(Math.Abs(host.Bounds(heading).Left - host.Bounds(cell).Left), 0, 0.5);
                Assert.True(heading.FontSize >= 13);
            }
            // Stretch alignment previously leaves the remove action taller than the permission/timeout cells.
            foreach (int column in new[] { 3, 4, 5 })
            {
                Control cell = Assert.Single(grid.Children, child => Grid.GetColumn(child) == column);
                Assert.InRange(Math.Abs(host.Bounds(cell).Center.Y - host.Bounds(grid).Center.Y), 0, 0.5);
            }
            TextBlock detail = Assert.Single(grid.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == row.Detail);
            Assert.True(detail.FontSize >= 13);
        }
    }
}
