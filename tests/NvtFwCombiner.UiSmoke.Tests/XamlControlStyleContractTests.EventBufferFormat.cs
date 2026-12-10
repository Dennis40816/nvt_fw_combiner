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
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Preserves the approved four-column Config editor geometry in both shipped themes.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, 1672, 941)]
    [InlineData(true, false, 1672, 941)]
    [InlineData(false, true, 980, 640)]
    public async Task EventBufferFormatReferenceGeometryRendersInBothThemes(
        bool useDarkTheme, bool traditionalChinese, double width, double height)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using EventBufferFormatConfigurationSession session = CreateEventBufferReferenceSession(workspace);
        MainWindowViewModel viewModel = await Task.Run(async () =>
        {
            Assert.True((await session.SaveAsync([.. session.CreateDefaultsDraft().Select(entry => entry! with { AliasName = EventBufferReferenceName })],
                TestContext.Current.CancellationToken)).Succeeded);
            return CreateEventBufferReferenceViewModel(session,
                traditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        }, TestContext.Current.CancellationToken);
        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await viewModel.Settings.EventBufferFormatLoadTask;
        Assert.Equal([EventBufferFirstValue, EventBufferSecondValue], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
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
            Assert.InRange(rail.Bounds.Width, 317.5, 318.5);
            Rect editorBounds = EventBufferBounds(editor, window);
            Assert.InRange(editorBounds.Right, width - 80, width);
            TextBlock pageTitle = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                control => control.Classes.Contains("pageTitle"));
            TextBlock pageSubtitle = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                control => control.Classes.Contains("pageSubtitle"));
            Assert.Equal(24, pageTitle.FontSize);
            Assert.Equal(13, pageSubtitle.FontSize);
            AssertEventBufferFits(EventBufferBounds(pageTitle, window), editorBounds);
            AssertEventBufferFits(EventBufferBounds(pageSubtitle, window), editorBounds);
            ComboBox identity = Assert.Single(editor.GetVisualDescendants().OfType<ComboBox>(),
                control => control.DataContext is EventBufferFormatDraftRowViewModel);
            TextBox alias = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>(), control => control.Text == EventBufferReferenceName);
            Assert.Equal(EventBufferReferenceName, Assert.IsType<EventBufferFormatIdentity>(identity.SelectedItem).DisplayName);
            Assert.Equal(13, identity.FontSize);
            Assert.Equal(13, alias.FontSize);
            Rect identityBounds = EventBufferBounds(identity, window);
            Rect aliasBounds = EventBufferBounds(alias, window);
            Assert.True(aliasBounds.Left > identityBounds.Right);
            Assert.InRange(Math.Abs(identityBounds.Center.Y - aliasBounds.Center.Y), 0, 8);
            Assert.InRange(aliasBounds.Height, 40, 48);
            Assert.InRange(identityBounds.Width, aliasBounds.Width * .75, aliasBounds.Width * 1.1);
            foreach (string byteLabel in new[] { $"0x{EventBufferFirstValue:X2}", $"0x{EventBufferSecondValue:X2}" })
            {
                TextBlock chipText = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                    control => control.Text == byteLabel);
                Border chip = chipText.GetVisualAncestors().OfType<Border>().First();
                Button removeValue = Assert.Single(chip.GetVisualDescendants().OfType<Button>());
                Assert.Equal($"{viewModel.Text.EventBufferFormatRemoveValueLabel} {byteLabel}",
                    AutomationProperties.GetName(removeValue));
                Assert.Equal(13, chipText.FontSize);
                AssertEventBufferFits(EventBufferBounds(chipText, window), EventBufferBounds(chip, window));
                if (width >= 1600)
                {
                    Assert.InRange(Math.Abs(EventBufferBounds(chipText, window).Center.Y - aliasBounds.Center.Y), 0, 4);
                }
            }
            Assert.All(editor.GetVisualDescendants().OfType<TextBox>().Where(control => control.IsEffectivelyVisible),
                control => AssertEventBufferFits(EventBufferBounds(control, window), editorBounds));
            TextBlock outputEffect = Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                control => control.DataContext is EventBufferFormatDraftRowViewModel && Grid.GetColumn(control) == 3 &&
                    control.Text == Assert.Single(viewModel.Settings.EventBufferFormatRows).OutputEffect);
            Assert.Equal(13, outputEffect.FontSize);
            Grid outputEffectRow = outputEffect.GetVisualAncestors().OfType<Grid>().First();
            AssertEventBufferFits(EventBufferBounds(outputEffect, window), EventBufferBounds(outputEffectRow, window));
            Button save = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.SaveEventBufferFormatCommand));
            Button discard = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.DiscardEventBufferFormatChangesCommand));
            Button restore = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.RestoreEventBufferFormatDefaultsCommand));
            Assert.Equal(14, Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(),
                block => block.Text == viewModel.Text.EventBufferFormatRecognitionValuesHint).FontSize);
            Rect saveBounds = EventBufferBounds(save, window);
            Assert.InRange(saveBounds.Bottom, height - 125, height - 5);
            Assert.InRange(Math.Abs(EventBufferBounds(discard, window).Center.Y - saveBounds.Center.Y), 0, 2);
            Assert.InRange(Math.Abs(EventBufferBounds(restore, window).Center.Y - saveBounds.Center.Y), 0, 2);
            Assert.All<Button>([save, discard, restore], control =>
            {
                // Preserve the shared semantic-action style, including its existing 13-point text.
                Assert.Equal(13, control.FontSize);
                AssertEventBufferFits(EventBufferBounds(control, window), editorBounds);
                Assert.False(string.IsNullOrWhiteSpace(control.GetValue(AutomationProperties.NameProperty)));
            });
            Assert.False(save.IsEnabled);
            Assert.False(discard.IsEnabled);
            Assert.True(restore.IsEnabled);
            Button reload = Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => ReferenceEquals(control.Command, viewModel.Settings.ReloadEventBufferFormatCommand));
            Assert.True(reload.IsEffectivelyEnabled);
            Assert.Equal(viewModel.Text.EventBufferFormatReloadLabel, AutomationProperties.GetName(reload));
            Assert.Equal(viewModel.Text.EventBufferFormatReloadHint, AutomationProperties.GetHelpText(reload));
            AssertEventBufferFits(EventBufferBounds(reload, window), editorBounds);

            // Exercise production bindings and keyboard commands, not just the draft methods.
            EventBufferFormatDraftRowViewModel row = Assert.Single(viewModel.Settings.EventBufferFormatRows);
            Button Action(System.Windows.Input.ICommand command)
            {
                return Assert.Single(editor.GetVisualDescendants().OfType<Button>(), control => control.Command == command);
            }
            PressSettingsControl(window, Action(row.BeginAddRecognitionValueCommand));
            RenderSettingsVersion(window);
            Assert.True(row.IsAddingRecognitionValue);
            TextBox byteInput = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>(),
                control => control.IsEffectivelyVisible && control.Text == "0x");
            Assert.Same(byteInput, window.FocusManager?.GetFocusedElement());
            byteInput.Text = "0x84";
            RenderSettingsVersion(window);
            Assert.Equal("0x84", row.RecognitionValueDraft);
            PressSettingsControl(window, Action(row.AddRecognitionValueCommand));
            RenderSettingsVersion(window);
            Assert.Equal([EventBufferFirstValue, EventBufferSecondValue, 0x84], row.RecognitionValues);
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
                control => control.Command == row.RemoveRecognitionValueCommand && control.CommandParameter is EventBufferFirstValue);
            PressSettingsControl(window, remove);
            RenderSettingsVersion(window);
            Assert.Equal([EventBufferSecondValue, 0x84], row.RecognitionValues);
            Assert.True(save.IsEnabled);
            Assert.False(reload.IsEffectivelyEnabled);
            Assert.Equal(viewModel.Text.EventBufferFormatUnsavedChangesLabel, viewModel.Settings.EventBufferFormatDraftStatus);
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
            Assert.Equal([EventBufferSecondValue, 0x84], row.RecognitionValues);
            // Removed chips can leave no focused descendant; the TopLevel Escape route must still work.
            PressSettingsControl(window, Assert.Single(editor.GetVisualDescendants().OfType<Button>(),
                control => control.Command == row.RemoveRecognitionValueCommand && control.CommandParameter is EventBufferSecondValue));
            RenderSettingsVersion(window);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
            RenderSettingsVersion(window);
            Assert.Same(keepEditing, window.FocusManager?.GetFocusedElement());
            PressSettingsControl(window, Action(viewModel.Settings.ConfirmEventBufferFormatCloseCommand));
            Assert.False(viewModel.IsSettingsModalOpen);
            Assert.Equal([EventBufferFirstValue, EventBufferSecondValue], Assert.Single(viewModel.Settings.EventBufferFormatRows).RecognitionValues);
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
        using EventBufferFormatConfigurationSession session = CreateEventBufferReferenceSession(workspace);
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

    // Editor geometry uses the synthetic configurable identity, independent of retired runtime routes.
    private const string EventBufferReferenceName = SyntheticAbFormatFamily.DisplayName;
    private const int EventBufferFirstValue = SyntheticAbFormatFamily.PrimaryRaw;
    private const int EventBufferSecondValue = SyntheticAbFormatFamily.SecondaryRaw;

    private static EventBufferFormatConfigurationSession CreateEventBufferReferenceSession(TempWorkspace workspace)
    {
        return new EventBufferFormatConfigurationSession("editor-test",
            [new EventBufferFormatIdentity(SyntheticAbFormatFamily.FormatId, EventBufferReferenceName)],
            [new EventBufferFormatDraftEntry(SyntheticAbFormatFamily.FormatId, null, [EventBufferFirstValue, EventBufferSecondValue])],
            new EventBufferFormatConfigurationStorage(new LocalFileStore(), workspace.PathFor("config.json")));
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
