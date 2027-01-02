using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

internal static class TrashIconTestAssertions
{
    internal static void States(Button button, Action render, double fontSize)
    {
        TrashIcon icon = Assert.IsType<TrashIcon>(button.Content);
        TextBlock glyph = Assert.Single(icon.GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(fontSize, icon.FontSize);
        Assert.Equal(fontSize, glyph.FontSize);
        Assert.False(icon.IsHitTestVisible);
        Assert.False(icon.Focusable);
        Assert.Equal("\uE74D", glyph.Text);
        Assert.Equal(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), glyph.FontFamily);
        button.Classes.Add("reducedMotion");
        IPseudoClasses states = button.Classes;
        try
        {
            foreach (string state in new[] { "rest", ":pointerover", ":pressed", ":focus-visible" })
            {
                if (state != "rest") { states.Set(state, true); }
                render();
                string role = !button.IsEffectivelyEnabled ? "NfcTextDisabledBrush" :
                    state is ":pointerover" or ":pressed" ? "NfcDangerTextStrongBrush" : "NfcDangerTextBrush";
                Assert.True(glyph.TryFindResource(role, glyph.ActualThemeVariant, out object? expected));
                Assert.Equal(button.IsEffectivelyEnabled, glyph.IsEffectivelyEnabled);
                Assert.Same(expected, glyph.Foreground);
                if (state != "rest") { states.Set(state, false); }
            }
        }
        finally
        {
            states.Set(":pointerover", false);
            states.Set(":pressed", false);
            states.Set(":focus-visible", false);
            render();
        }
    }
}
