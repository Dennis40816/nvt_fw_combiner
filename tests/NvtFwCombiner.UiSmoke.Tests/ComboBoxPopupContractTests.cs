// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The drop-down list floats 4 DIP below the control, is at most 330 DIP high and scrolls past that.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class ComboBoxPopupContractTests
{
    private const double PopupGap = 4;

    /// <summary>The NFC drop-down tokens keep the values of the Core list tokens they mirror.</summary>
    [AvaloniaFact]
    public void PopupTokensMatchTheCoreListTokens()
    {
        // Core's ListTokens.axaml needs the Core control and toggle tokens, so load them as the Core theme does.
        IResourceDictionary appResources = Avalonia.Application.Current!.Resources;
        var loaded = new List<IResourceProvider>();
        foreach (string file in new[] { "ControlTokens", "ToggleTokens", "ShapeSquare", "ListTokens" })
        {
            var uri = new Uri($"avares://Nvt.Core.Avalonia/Theme/{file}.axaml");
            loaded.Add(new ResourceInclude(uri) { Source = uri });
        }

        foreach (IResourceProvider provider in loaded)
        {
            appResources.MergedDictionaries.Add(provider);
        }

        try
        {
            double coreHeight = CoreResource<double>("Nvt.ComboBox.DropDownMaxHeight", ThemeVariant.Light);
            Thickness coreMargin = CoreResource<Thickness>("Nvt.Menu.PopupShadowMargin", ThemeVariant.Light);
            Thickness margin = CoreResource<Thickness>("NfcComboBoxPopupShadowMargin", ThemeVariant.Light);

            Assert.Equal(coreMargin, margin);
            Assert.Equal(coreMargin.Left, coreMargin.Top);
            Assert.Equal(coreHeight + (2 * coreMargin.Left), CoreResource<double>("NfcComboBoxPopupMaxHeight", ThemeVariant.Light));
            Assert.Equal(-coreMargin.Left, CoreResource<double>("NfcComboBoxPopupHorizontalOffset", ThemeVariant.Light));
            Assert.Equal(PopupGap - coreMargin.Left, CoreResource<double>("NfcComboBoxPopupVerticalOffset", ThemeVariant.Light));
            foreach (ThemeVariant variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                Assert.Equal(
                    CoreResource<BoxShadows>("Nvt.Menu.PopupShadow", variant).ToString(),
                    CoreResource<BoxShadows>("NfcComboBoxPopupShadow", variant).ToString());
            }
        }
        finally
        {
            foreach (IResourceProvider provider in loaded)
            {
                _ = appResources.MergedDictionaries.Remove(provider);
            }
        }
    }

    /// <summary>The list has the control's left edge and width, a 4 DIP gap, a 330 DIP limit, a shadow and a check on the chosen row.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PopupFloatsBelowTheControlAndScrollsAt330(bool dark)
    {
        using var workspace = TempWorkspace.Create("combo-popup");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        host.Shell.SelectedTheme = dark ? "Dark" : "Light";
        host.Render();
        ComboBox picker = Assert.Single(host.Window.GetVisualDescendants().OfType<ComboBox>(), static control => control.Name == "WorkflowIcPicker");
        picker.ItemsSource = Enumerable.Range(0, 20).Select(static n => "NT519" + (10 + n)).ToList();
        picker.SelectedIndex = 6;
        picker.IsDropDownOpen = true;
        host.Render();

        Popup popup = picker.GetVisualDescendants().OfType<Popup>().Single();
        Border surface = Assert.IsType<Border>(popup.Child);
        Point controlOrigin = Assert.IsType<Point>(picker.TranslatePoint(default, host.Window));
        Point surfaceOrigin = Assert.IsType<Point>(surface.TranslatePoint(default, host.Window));
        Assert.Equal(controlOrigin.X, surfaceOrigin.X);
        Assert.Equal(controlOrigin.Y + picker.Bounds.Height + PopupGap, surfaceOrigin.Y);
        Assert.Equal(picker.Bounds.Width, surface.Bounds.Width);
        Assert.Equal(330, surface.Bounds.Height);
        Assert.Equal(new CornerRadius(6), surface.CornerRadius);
        Assert.True(surface.BoxShadow.Count > 0);
        ScrollViewer scroll = surface.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);

        var rows = Enumerable.Range(0, picker.ItemCount).Select(picker.ContainerFromIndex).OfType<ComboBoxItem>().ToList();
        ComboBoxItem chosen = Assert.Single(rows, static row => row.IsSelected);
        Point rowOrigin = Assert.IsType<Point>(rows[0].TranslatePoint(default, host.Window));
        Assert.Equal(surfaceOrigin.X + 1 + 4, rowOrigin.X);
        Assert.Equal(28, Assert.IsType<Point>(rows[1].TranslatePoint(default, host.Window)).Y - rowOrigin.Y);
        Assert.All(rows, static row => Assert.Null(row.FocusAdorner));
        Assert.True(Check(chosen).IsVisible);
        Assert.All(rows.Where(row => row != chosen), row => Assert.False(Check(row).IsVisible));
        picker.IsDropDownOpen = false;

        ComboBox mode = Assert.Single(host.Window.GetVisualDescendants().OfType<ComboBox>(),
            control => control.Name == "ModeSelector" && control.IsEffectivelyVisible);
        mode.IsDropDownOpen = true;
        host.Render();
        Border modeSurface = Assert.IsType<Border>(Assert.Single(mode.GetVisualDescendants().OfType<Popup>()).Child);
        Assert.Equal(host.Bounds(mode).Left, host.Bounds(modeSurface).Left);
        Assert.Equal(host.Bounds(mode).Right, host.Bounds(modeSurface).Right);
        Assert.Equal(host.Bounds(mode).Bottom + PopupGap, host.Bounds(modeSurface).Top);
        mode.IsDropDownOpen = false;
    }

    private static Avalonia.Controls.Shapes.Path Check(ComboBoxItem row)
    {
        return Assert.Single(row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>(), static path => path.Name == "SelectedCheck");
    }

    private static T CoreResource<T>(string key, ThemeVariant variant)
    {
        Assert.True(Avalonia.Application.Current!.TryGetResource(key, variant, out object? value), key);
        return Assert.IsType<T>(value);
    }
}
