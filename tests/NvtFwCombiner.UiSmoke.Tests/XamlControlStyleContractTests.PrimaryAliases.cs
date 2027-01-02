using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Build and output confirmation render the primary palette without alias state overrides.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task PrimaryActionsRenderSharedRoleStates(bool dark, bool confirmation)
    {
        using var workspace = TempWorkspace.Create("primary-role-states");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        await host.LoadGeneralAsync(workspace);
        Button action = host.Window.BuildPart<Button>("Merge", "BuildButton");
        if (confirmation)
        {
            await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
            host.Render();
            OutputDeliveryConfirmationModal modal = host.Window.GetVisualDescendants()
                .OfType<OutputDeliveryConfirmationModal>().Single(control => control.IsEffectivelyVisible);
            action = modal.FindControl<Button>("ConfirmButton")!;
        }

        // On the base, both disabled surfaces use the action/rail palette and the Build label keeps its accent text.
        // The remaining states guard the unchanged primary text, icon and surface colours during alias removal.
        AssertRenderedButtonRoleStates(host, [action], dark,
            confirmation ? "confirm-output" : "build");
        Assert.True(action.IsEffectivelyEnabled);
        if (confirmation)
        {
            Assert.Equal(72, action.MinWidth);
            Assert.Equal(new Thickness(14, 0), action.Padding);
        }
        else
        {
            Assert.Equal(new Size(44, 44), action.Bounds.Size);
            Assert.Equal(new Thickness(0), action.Padding);
        }
    }

    /// <summary>Install, Switch and disabled Current rows render secondary colours in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionRowsRenderSharedSecondaryStates(bool dark)
    {
        using var workspace = TempWorkspace.Create("version-role-states");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1584, 997, dark);
        MainWindowViewModel shell = host.Shell;
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.ApplyVersionSnapshot(CreateApprovedSettingsReferenceSnapshot());
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        host.Render();
        Button[] rows = [.. host.Window.GetVisualDescendants().OfType<Button>().Where(button =>
            button.DataContext is SettingsVersionRowViewModel &&
            button.Command == shell.Settings.RequestVersionPrimaryActionCommand)];

        // On the base, enabled rows have an accent border/text at rest and accent text at focus.
        // Hover, pressed and disabled already match secondary; those checks prevent state regressions.
        // The update banner is captured unchanged: its approved solid-primary reference remains authoritative.
        AssertRenderedButtonRoleStates(host, rows, dark, "versions");
        Assert.Equal(3, rows.Length);
        Assert.Equal(2, rows.Count(button => button.IsEffectivelyEnabled));
        Assert.All(rows, static button => Assert.Equal(88, button.MinWidth));
    }

    private static void AssertRenderedButtonRoleStates(
        MergeOutputLayoutTestHost host, Button[] buttons, bool dark, string screen)
    {
        foreach (Button button in buttons) { button.Classes.Add("reducedMotion"); }
        bool[] enabled = [.. buttons.Select(static button => button.IsEnabled)];
        bool floating = buttons[0].Classes.Contains("floating");
        var samples = new List<(string State, IBrush? Background, IBrush? Border, IBrush?[] Text, IBrush?[] Icons)>();
        foreach (string state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
        {
            for (int index = 0; index < buttons.Length; index++)
            {
                Button button = buttons[index];
                bool active = enabled[index] && state != "disabled";
                button.SetCurrentValue(InputElement.IsEnabledProperty, active);
                var pseudoClasses = (IPseudoClasses)button.Classes;
                // Exercise visual states without invoking Build, delivery, installation or switching commands.
                // A mouse press keeps the pointer over the button, so the pressed state carries both.
                pseudoClasses.Set(":pointerover", active && state is "hover" or "pressed");
                pseudoClasses.Set(":pressed", active && state == "pressed");
                pseudoClasses.Set(":focus-visible", active && state == "focus");
            }

            // Opening Settings reapplies saved preferences; pin the requested theme immediately before capture.
            host.Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            host.Render();
            host.Capture($"button-aliases-{screen}-{state}-{(dark ? "dark" : "light")}");
            foreach (Button button in buttons)
            {
                Border presenter = CoreButtonFrame(button);
                samples.Add((
                    button.IsEffectivelyEnabled ? state : "disabled",
                    presenter.Background,
                    presenter.BorderBrush,
                    [.. button.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Foreground)],
                    [.. button.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>()
                        .Where(static icon => icon.Classes.Contains("railActionIcon")).Select(static icon => icon.Fill)]));
            }
        }

        for (int index = 0; index < buttons.Length; index++)
        {
            Button button = buttons[index];
            button.SetCurrentValue(InputElement.IsEnabledProperty, enabled[index]);
            var pseudoClasses = (IPseudoClasses)button.Classes;
            pseudoClasses.Set(":pointerover", false);
            pseudoClasses.Set(":pressed", false);
            pseudoClasses.Set(":focus-visible", false);
        }
        host.Render();

        // Keep every capture above the new assertions so the host can also obtain all before frames on the base.
        Assert.NotEmpty(samples);
        foreach ((string State, IBrush? Background, IBrush? Border, IBrush?[] Text, IBrush?[] Icons) sample in samples)
        {
            (string background, string border, string foreground) = (floating, sample.State) switch
            {
                (true, "normal" or "focus") => ("NfcAccentBrush", "NfcAccentBrush", "Nvt.Button.PrimaryLabelBrush"),
                (true, "hover" or "pressed") => ("NfcAccentStrongBrush", "NfcAccentStrongBrush", "Nvt.Button.PrimaryLabelBrush"),
                (true, "disabled") => ("NfcSurfaceSubtleBrush", "NfcBorderMutedBrush", "NfcTextDisabledBrush"),
                (false, "normal" or "focus") => ("Nvt.Button.Accent.RestBrush", "Nvt.Button.Accent.RestBrush", "NfcAccentBrush"),
                (false, "hover") => ("Nvt.Button.Accent.HoverFillBrush", "Nvt.Button.Accent.HoverBorderBrush", "NfcAccentStrongBrush"),
                (false, "pressed") => ("Nvt.Button.Accent.PressedFillBrush", "Nvt.Button.Accent.PressedBorderBrush", "NfcAccentStrongBrush"),
                (false, "disabled") => ("Transparent", "Transparent", "NfcTextDisabledBrush"),
                _ => throw new InvalidOperationException("Unknown button visual state."),
            };
            if (background == "Transparent")
            {
                Assert.Equal(Colors.Transparent, Assert.IsType<ISolidColorBrush>(sample.Background, exactMatch: false).Color);
                Assert.Equal(Colors.Transparent, Assert.IsType<ISolidColorBrush>(sample.Border, exactMatch: false).Color);
            }
            else
            {
                AssertOutputLayoutBrush(sample.Background, background, dark);
                AssertOutputLayoutBrush(sample.Border, border, dark);
            }
            Assert.NotEmpty(sample.Text);
            Assert.All(sample.Text, brush => AssertOutputLayoutBrush(brush, foreground, dark));
            Assert.All(sample.Icons, brush => AssertOutputLayoutBrush(brush, foreground, dark));
        }
    }
}
