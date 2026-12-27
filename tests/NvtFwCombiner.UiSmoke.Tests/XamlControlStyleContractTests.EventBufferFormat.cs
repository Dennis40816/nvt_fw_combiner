using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Automation;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Checks the two-part editor, per-map addresses and keyboard actions in both shipped themes.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, 1672, 941)]
    [InlineData(true, false, 1672, 941)]
    [InlineData(false, true, 980, 640)]
    [InlineData(false, false, 940, 640)]
    public async Task EventBufferFormatReferenceGeometryRendersInBothThemes(
        bool useDarkTheme, bool traditionalChinese, double width, double height)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (MainWindowViewModel viewModel, IReadOnlyList<EventBufferFormatOutputEffect> effects) = await Task.Run(async () =>
        {
            CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
                configurationPath: workspace.PathFor("config.json"));
            IEventBufferFormatConfigurationSession session = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
            Assert.True((await session.SaveAsync([.. session.CreateDefaultsDraft().Select(entry => entry! with { AliasName = "Desay" })],
                TestContext.Current.CancellationToken)).Succeeded);
            return (CreateEventBufferReferenceViewModel(session,
                traditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English), session.Catalog.OutputEffects);
        }, TestContext.Current.CancellationToken);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal([0x97, 0xA6], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
        Assert.False(viewModel.Settings.HasEventBufferFormatUnsavedChanges);
        var modal = new SettingsModal { DataContext = viewModel, IsOpen = true };
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light,
            DataContext = viewModel,
            Content = modal,
        };
        AddSettingsAcceptanceResources(window);

        try
        {
            window.Show();
            window.Measure(new Size(width, height));
            window.Arrange(new Rect(0, 0, width, height));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            // Retain the complete actual render even when a geometry assertion below is red.
            using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
            Assert.NotNull(frame);
            string? visualOutput = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
            if (!string.IsNullOrWhiteSpace(visualOutput))
            {
                _ = Directory.CreateDirectory(visualOutput);
                frame.SavePng(Path.Combine(visualOutput, $"event-buffer-format-{width}x{height}-{(useDarkTheme ? "dark" : "light")}-{(traditionalChinese ? "zh-Hant" : "en")}.png"));
            }

            Assert.Equal(new Size(width, height), window.Bounds.Size);
            Grid editor = window.GetVisualDescendants()
                .OfType<Grid>()
                .Single(grid => grid.Name == "EventBufferFormatPageRoot");
            Border rail = Assert.Single(window.GetVisualDescendants().OfType<Border>(), control => control.Name == "SettingsNavigationRail");
            Assert.InRange(rail.Bounds.Width, 295.5, 296.5);
            Rect editorBounds = EventBufferBounds(editor, window);
            Assert.InRange(editorBounds.Right, width - 80, width);
            TextBlock pageTitle = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                control => control.Classes.Contains("pageTitle"));
            Assert.Equal(16, pageTitle.FontSize);
            Assert.Equal(viewModel.Text.EventBufferFormatSubtitle, ToolTip.GetTip(pageTitle));
            AssertEventBufferFits(EventBufferBounds(pageTitle, window), editorBounds);
            TextBlock Label(string text)
            {
                return Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                    control => control.IsEffectivelyVisible && control.Text == text);
            }

            Assert.DoesNotContain(editor.GetVisualDescendants().OfType<TextBlock>(), control =>
                control.IsEffectivelyVisible && control.Text == viewModel.Text.EventBufferFormatBuiltInLabel);
            ComboBox identity = Assert.Single(editor.GetVisualDescendants().OfType<ComboBox>(),
                control => control.DataContext is EventBufferFormatDraftRowViewModel);
            TextBox alias = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>(), control => control.Text == "Desay");
            Assert.Equal("Desay", Assert.IsType<EventBufferFormatIdentity>(identity.SelectedItem).DisplayName);
            Assert.Equal(13, identity.FontSize);
            Assert.Equal(13, alias.FontSize);
            Assert.Equal(viewModel.Text.EventBufferFormatAliasPlaceholder, alias.PlaceholderText);
            TextBlock placeholder = Assert.Single(alias.GetVisualDescendants().OfType<TextBlock>(), control => control.Name == "PART_Placeholder");
            Assert.Equal(1, placeholder.Opacity);
            AssertBrushMatchesThemeToken(placeholder.Foreground, "NfcTextMutedBrush", useDarkTheme);
            Assert.Equal(default, alias.BorderThickness);
            Assert.Equal(default, identity.BorderThickness);
            AssertBrushMatchesThemeToken(alias.Background, "NfcSurfaceSubtleBrush", useDarkTheme);
            AssertBrushMatchesThemeToken(identity.Background, "NfcSurfaceSubtleBrush", useDarkTheme);
            Rect identityBounds = EventBufferBounds(identity, window);
            Rect aliasBounds = EventBufferBounds(alias, window);
            Assert.True(aliasBounds.Top > identityBounds.Bottom);
            Assert.Equal(identityBounds.Left, aliasBounds.Left);
            Assert.Equal(identityBounds.Size, aliasBounds.Size);
            Assert.Equal(32, aliasBounds.Height);
            Assert.True(aliasBounds.Width >= 100, $"The inputs are cut off at {aliasBounds.Width}.");
            TextBlock idLabel = Label(viewModel.Text.EventBufferFormatUniqueIdLabel);
            TextBlock valuesLabel = Label(viewModel.Text.EventBufferFormatRecognitionValuesLabel);
            Assert.Equal(viewModel.Text.EventBufferFormatIdentityHint, ToolTip.GetTip(idLabel));
            Assert.Equal(viewModel.Text.EventBufferFormatRecognitionValuesHint, ToolTip.GetTip(valuesLabel));
            foreach (TextBlock label in new[] { idLabel, Label(viewModel.Text.EventBufferFormatAliasLabel), valuesLabel })
            {
                Assert.Equal(13, label.FontSize);
                Rect bounds = EventBufferBounds(label, window);
                Assert.Equal(EventBufferBounds(idLabel, window).Left, bounds.Left);
                Assert.True(bounds.Right < identityBounds.Left);
            }
            foreach (string byteLabel in new[] { "0x97", "0xA6" })
            {
                TextBlock chipText = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                    control => control.Text == byteLabel);
                Border chip = chipText.GetVisualAncestors().OfType<Border>().First();
                Button removeValue = Assert.Single(chip.GetVisualDescendants().OfType<Button>());
                Assert.Equal($"{viewModel.Text.EventBufferFormatRemoveValueLabel} {byteLabel}",
                    AutomationProperties.GetName(removeValue));
                Assert.Equal(viewModel.Text.EventBufferFormatRemoveValueLabel, ToolTip.GetTip(removeValue));
                Assert.Equal(new Size(24, 24), removeValue.Bounds.Size);
                AssertBrushMatchesThemeToken(Assert.Single(removeValue.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()).Stroke,
                    "NfcDangerTextBrush", useDarkTheme);
                Assert.Equal(13, chipText.FontSize);
                AssertEventBufferFits(EventBufferBounds(chipText, window), EventBufferBounds(chip, window));
                Assert.True(EventBufferBounds(chip, window).Top > aliasBounds.Bottom);
            }
            Assert.All(editor.GetVisualDescendants().OfType<TextBox>().Where(control => control.IsEffectivelyVisible),
                control => AssertEventBufferFits(EventBufferBounds(control, window), editorBounds));
            Rect heading = EventBufferBounds(Label(viewModel.Text.EventBufferFormatOutputStartLabel), window);
            if (width > 940)
            {
                Assert.True(heading.Left > identityBounds.Right);
            }
            else
            {
                // The narrow card shows the start addresses under the recognition values.
                Assert.True(heading.Top > aliasBounds.Bottom && heading.Left < identityBounds.Right);
            }
            Grid[] lines = [.. editor.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.DataContext is EventBufferFormatOutputPresentation)];
            Assert.Equal(effects.Count, lines.Length);
            double previousBottom = heading.Bottom;
            foreach ((EventBufferFormatOutputEffect effect, Grid line) in effects.Zip(lines))
            {
                Rect bounds = EventBufferBounds(line, window);
                AssertEventBufferFits(bounds, editorBounds);
                Assert.True(bounds.Top >= previousBottom);
                previousBottom = bounds.Bottom;
                TextBlock[] fields = [.. line.Children.OfType<TextBlock>()];
                Assert.Equal([effect.MemberId, effect.CapacityBytes == 512 * 1024 ? "512 KB" : "1 MB", $"0x{effect.TpBRange.Start:X}"],
                    fields.Select(field => field.Text));
                Assert.Equal(line.FindResource("NfcTechnicalFontFamily"), fields[2].FontFamily);
                Assert.All(fields, field => AssertEventBufferFits(EventBufferBounds(field, window), bounds));
                Assert.DoesNotContain(editor.GetVisualDescendants().OfType<TextBlock>(), control =>
                    control.Text?.Contains(effect.MapId, StringComparison.Ordinal) == true);
            }
            Button save = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.SaveEventBufferFormatCommand));
            Button discard = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.DiscardEventBufferFormatChangesCommand));
            Button restore = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.RestoreEventBufferFormatDefaultsCommand));
            Rect saveBounds = EventBufferBounds(save, window);
            Assert.InRange(saveBounds.Bottom, height - 125, height - 5);
            Assert.InRange(Math.Abs(EventBufferBounds(discard, window).Center.Y - saveBounds.Center.Y), 0, 2);
            Assert.True(EventBufferBounds(discard, window).Right < saveBounds.Left);
            Assert.Contains("textAction", restore.Classes);
            Assert.InRange(Math.Abs(EventBufferBounds(restore, window).Center.Y - EventBufferBounds(pageTitle, window).Center.Y), 0, 2);
            Assert.All<Button>([save, discard, restore], control =>
            {
                Assert.Equal(13, control.FontSize);
                AssertEventBufferFits(EventBufferBounds(control, window), editorBounds);
                Assert.False(string.IsNullOrWhiteSpace(control.GetValue(AutomationProperties.NameProperty)));
            });
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(discard.IsEffectivelyEnabled);
            Assert.True(restore.IsEffectivelyEnabled);
            Assert.Empty(viewModel.Settings.EventBufferFormatDraftStatus);
            Assert.DoesNotContain(editor.GetVisualDescendants().OfType<Button>(), control => control.Name == "IcFilesEntry");
            Button reload = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.ReloadEventBufferFormatCommand));
            Assert.True(reload.IsEffectivelyEnabled);
            Assert.Equal(viewModel.Text.EventBufferFormatReloadLabel, AutomationProperties.GetName(reload));
            Assert.Equal(viewModel.Text.EventBufferFormatReloadHint, AutomationProperties.GetHelpText(reload));
            Assert.Equal(viewModel.Text.EventBufferFormatReloadHint, ToolTip.GetTip(reload));
            Assert.True(EventBufferBounds(reload, window).Left > EventBufferBounds(restore, window).Right);
            AssertEventBufferFits(EventBufferBounds(reload, window), editorBounds);
            Avalonia.Controls.Shapes.Path reloadIcon = Assert.Single(
                reload.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
            TextBlock restoreText = Assert.Single(restore.GetVisualDescendants().OfType<TextBlock>());
            double iconCentre = EventBufferInkCentre(frame, EventBufferBounds(reloadIcon, window));
            double textCentre = EventBufferInkCentre(frame, EventBufferBounds(restoreText, window));
            Assert.InRange(Math.Abs(iconCentre - textCentre), 0, 0.5);

            // Exercise production bindings and keyboard commands, not just the draft methods.
            EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
            Button Action(System.Windows.Input.ICommand command)
            {
                return Assert.Single(editor.GetVisualDescendants().OfType<Button>(), control => control.Command == command);
            }
            PressSettingsControl(window, Action(row.BeginAddRecognitionValueCommand));
            RenderSettingsVersion(window);
            Assert.True(row.IsAddingRecognitionValue);
            Assert.False(Action(row.BeginAddRecognitionValueCommand).IsEffectivelyVisible);
            Assert.Equal(viewModel.Text.EventBufferFormatAddLabel, Action(row.AddRecognitionValueCommand).Content);
            TextBox byteInput = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>(),
                control => control.IsEffectivelyVisible && control.Text == "0x");
            Assert.Same(byteInput, window.FocusManager?.GetFocusedElement());
            byteInput.Text = "0x84";
            RenderSettingsVersion(window);
            Assert.Equal("0x84", row.RecognitionValueDraft);
            PressSettingsControl(window, Action(row.AddRecognitionValueCommand));
            RenderSettingsVersion(window);
            Assert.Equal([0x97, 0xA6, 0x84], row.RecognitionValues);
            Assert.Same(Action(row.BeginAddRecognitionValueCommand), window.FocusManager?.GetFocusedElement());

            PressSettingsControl(window, Action(row.BeginAddRecognitionValueCommand));
            RenderSettingsVersion(window);
            Assert.Same(byteInput, window.FocusManager?.GetFocusedElement());
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            RenderSettingsVersion(window);
            Assert.True(viewModel.IsSettingsModalOpen);
            Assert.False(row.IsAddingRecognitionValue);
            Assert.Same(Action(row.BeginAddRecognitionValueCommand), window.FocusManager?.GetFocusedElement());
            Button remove = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => control.Command == row.RemoveRecognitionValueCommand && control.CommandParameter is 0x97);
            PressSettingsControl(window, remove);
            RenderSettingsVersion(window);
            Assert.Equal([0xA6, 0x84], row.RecognitionValues);
            Assert.True(save.IsEffectivelyEnabled);
            Assert.False(reload.IsEffectivelyEnabled);
            AssertBrushMatchesThemeToken(Assert.Single(reload.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()).Stroke,
                "NfcTextDisabledBrush", useDarkTheme);
            Rect unsaved = EventBufferBounds(Label(viewModel.Text.EventBufferFormatUnsavedChangesLabel), window);
            Assert.True(unsaved.Right < EventBufferBounds(discard, window).Left);
            Assert.InRange(Math.Abs(unsaved.Center.Y - saveBounds.Center.Y), 0, 2);
            _ = alias.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            RenderSettingsVersion(window);
            Assert.True(viewModel.IsSettingsModalOpen);
            Assert.True(viewModel.Settings.IsEventBufferFormatCloseConfirmationOpen);
            _ = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && button.Classes.Contains("primary"));

            Button keepEditing = Action(viewModel.Settings.CancelEventBufferFormatCloseCommand);
            Button discardClose = Action(viewModel.Settings.ConfirmEventBufferFormatCloseCommand);
            Assert.Same(keepEditing, window.FocusManager?.GetFocusedElement());
            Assert.False(alias.IsEffectivelyEnabled);
            Assert.False(restore.IsEffectivelyEnabled);
            Assert.False(rail.IsEffectivelyEnabled);
            Assert.False(modal.FindControl<Button>("CloseButton")!.IsEffectivelyEnabled);
            if (!string.IsNullOrWhiteSpace(visualOutput))
            {
                using Avalonia.Media.Imaging.Bitmap? confirmationFrame = window.GetLastRenderedFrame();
                Assert.NotNull(confirmationFrame);
                confirmationFrame.SavePng(Path.Combine(visualOutput,
                    $"config-confirmation-{width}x{height}-{(useDarkTheme ? "dark" : "light")}-{(traditionalChinese ? "zh-Hant" : "en")}.png"));
            }
            foreach (Button expected in new[] { discardClose, keepEditing, discardClose, keepEditing })
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "");
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "");
                RenderSettingsVersion(window);
                Assert.Same(expected, window.FocusManager?.GetFocusedElement());
            }
            window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, "");
            window.KeyRelease(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, "");
            RenderSettingsVersion(window);
            Assert.Same(discardClose, window.FocusManager?.GetFocusedElement());
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "");
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "");
            RenderSettingsVersion(window);
            Assert.Same(keepEditing, window.FocusManager?.GetFocusedElement());
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            RenderSettingsVersion(window);
            Assert.True(viewModel.IsSettingsModalOpen);
            Assert.False(viewModel.Settings.IsEventBufferFormatCloseConfirmationOpen);
            Assert.True(alias.IsEffectivelyEnabled);
            Assert.True(rail.IsEffectivelyEnabled);
            Assert.Same(alias, window.FocusManager?.GetFocusedElement());
            viewModel.CloseSettingsCommand.Execute(null);
            RenderSettingsVersion(window);
            PressSettingsControl(window, Action(viewModel.Settings.CancelEventBufferFormatCloseCommand));
            Assert.False(viewModel.Settings.IsEventBufferFormatCloseConfirmationOpen);
            Assert.Equal([0xA6, 0x84], row.RecognitionValues);
            // Removed chips can leave no focused descendant; the TopLevel Escape route must still work.
            PressSettingsControl(window, Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => control.Command == row.RemoveRecognitionValueCommand && control.CommandParameter is 0xA6));
            RenderSettingsVersion(window);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            RenderSettingsVersion(window);
            Assert.Same(keepEditing, window.FocusManager?.GetFocusedElement());
            PressSettingsControl(window, Action(viewModel.Settings.ConfirmEventBufferFormatCloseCommand));
            Assert.False(viewModel.IsSettingsModalOpen);
            Assert.Equal([0x97, 0xA6], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
        }
        finally
        {
            window.Close();
        }
    }

    private static Rect EventBufferBounds(Control control, Window window)
    {
        return new(Assert.IsType<Point>(control.TranslatePoint(new Point(), window)), control.Bounds.Size);
    }

    // Vertical centre of the drawn pixels of one control, so the check follows what the eye sees.
    private static double EventBufferInkCentre(Avalonia.Media.Imaging.Bitmap frame, Rect bounds)
    {
        Rect around = bounds.Inflate(2);
        PixelRect region = new((int)around.Left, (int)around.Top, (int)around.Width, (int)around.Height);
        int stride = region.Width * 4;
        byte[] pixels = new byte[stride * region.Height];
        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(region, handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        // The first pixel is background, so any clearly different pixel is drawn content.
        int[] rows = [.. Enumerable.Range(0, region.Height).Where(y => Enumerable.Range(0, region.Width).Any(x =>
            Enumerable.Range(0, 3).Any(channel => Math.Abs(pixels[(y * stride) + (x * 4) + channel] - pixels[channel]) > 48)))];
        Assert.NotEmpty(rows);
        return region.Y + ((rows[0] + rows[^1] + 1) / 2.0);
    }

    private static void AssertEventBufferFits(Rect control, Rect container)
    {
        Assert.True(control.Width > 0 && control.Height > 0);
        Assert.InRange(control.Left, container.Left - 1, container.Right);
        Assert.InRange(control.Right, container.Left, container.Right + 1);
        Assert.InRange(control.Bottom, container.Top, container.Bottom + 1);
    }

    /// <summary>First load exposes active defaults; editing enables the already-mounted Save action.</summary>
    [AvaloniaFact]
    public async Task EventBufferFormatMountedBeforeFirstLoadEnablesSaveAndRestore()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("config.json"));
        IEventBufferFormatConfigurationSession session = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        var acquisition = new TaskCompletionSource<IEventBufferFormatConfigurationSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainWindowViewModel viewModel = await Task.Run(
            () => CreateEventBufferReferenceViewModel(session, ShellLanguage.English, acquisition.Task), TestContext.Current.CancellationToken);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        var modal = new SettingsModal { DataContext = viewModel, IsOpen = true };
        var window = new Window
        {
            Width = 1672,
            Height = 941,
            Content = modal,
        };
        AddSettingsAcceptanceResources(window);
        try
        {
            window.Show();
            RenderSettingsVersion(window);
            Button save = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                control => control.Command == viewModel.Settings.SaveEventBufferFormatCommand);
            Button restore = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                control => control.Command == viewModel.Settings.RestoreEventBufferFormatDefaultsCommand);
            Assert.True(viewModel.Settings.IsEventBufferFormatLoading);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(restore.IsEffectivelyEnabled);
            acquisition.SetResult(session);
            await viewModel.Settings.EventBufferFormatLoadTask;
            RenderSettingsVersion(window);
            TextBlock badge = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(),
                control => control.IsEffectivelyVisible && control.Text == viewModel.Text.EventBufferFormatBuiltInLabel);
            Assert.Equal(viewModel.Text.EventBufferFormatBuiltInHint, ToolTip.GetTip(badge));
            Assert.Equal(viewModel.Settings.EventBufferFormatRows.Count, modal.ObservedEventBufferFormatRowCount);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.True(restore.IsEffectivelyEnabled);
            Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName = "Edited defaults";
            RenderSettingsVersion(window);
            Assert.True(save.IsEffectivelyEnabled);
            PressSettingsControl(window, restore);
            Assert.Equal(viewModel.Settings.EventBufferFormatRows.Count, modal.ObservedEventBufferFormatRowCount);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.Single(viewModel.Settings.EventBufferFormatRows).AliasName = "Saved defaults";
            RenderSettingsVersion(window);
            PressSettingsControl(window, save);
            await Assert.IsType<Task>(viewModel.Settings.SaveEventBufferFormatCommand.ExecutionTask, exactMatch: false);
            RenderSettingsVersion(window);
            Assert.False(badge.IsEffectivelyVisible);
            Assert.Equal(viewModel.Settings.EventBufferFormatRows.Count, modal.ObservedEventBufferFormatRowCount);
            Assert.Equal(EventBufferFormatConfigurationStatus.Ready, session.Current.Status);
            Assert.False(session.Current.UsesBuiltInDefaults);
            Assert.Equal("Saved defaults", Assert.Single(session.Current.Configuration!.Entries).AliasName);
        }
        finally
        {
            _ = acquisition.TrySetResult(session);
            window.Close();
        }
    }

    private static MainWindowViewModel CreateEventBufferReferenceViewModel(IEventBufferFormatConfigurationSession session, ShellLanguage language,
        Task<IEventBufferFormatConfigurationSession>? acquisition = null)
    {
        PresentationHostServices original = PresentationTestHost.CreateServices(ApplicationVersionProvider.InformationalVersion);
        var services = new PresentationHostServices(original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter, original.RawBinaryEditorFileSessions,
            original.CanonicalCatalogLoader, original.ExternalEnvironmentLoader, original.LocalFiles,
            original.LocalStateDirectory,
            versionManagement: null, managedApplicationStartup: null, stableLauncherHandoff: null,
            eventBufferFormatConfigurationSessionFactory: _ => acquisition ?? Task.FromResult(session));
        return PresentationTestHost.PublishCanonicalCatalog(services, ShellViewModelFactory.Create(services, language));
    }

}
