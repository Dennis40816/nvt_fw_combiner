using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Version styles load with Settings and survive close and reopen in either theme.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionStylesBelongToDeferredSettingsOnFirstOpenAndReopen(bool dark)
    {
        MainWindowViewModel viewModel = await Task.Run(
            () => PresentationTestHost.CreateViewModel(ShellLanguage.English),
            TestContext.Current.CancellationToken);
        viewModel.Settings.ApplyVersionSnapshot(CreateApprovedSettingsReferenceSnapshot());
        SettingsModal modal = new() { DataContext = viewModel, IsVisible = false };
        TextBlock outside = new() { Classes = { "versionPageTitle" } };
        Window window = new()
        {
            Width = 1584,
            Height = 997,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new Grid { Children = { outside, modal } },
        };
        AddSettingsAcceptanceResources(window);
        try
        {
            window.Show();
            RenderSettingsVersion(window);
            Assert.NotEqual(16, outside.FontSize);
            viewModel.OpenSettingsCommand.Execute(null);
            viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
            modal.IsVisible = true;
            modal.IsOpen = true;
            AssertDeferredVersionStylesAndClose(window, modal, viewModel);

            modal.IsOpen = false;
            modal.IsVisible = false;
            viewModel.OpenSettingsCommand.Execute(null);
            viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
            modal.IsVisible = true;
            modal.IsOpen = true;
            AssertDeferredVersionStylesAndClose(window, modal, viewModel);
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertDeferredVersionStylesAndClose(
        Window window, SettingsModal modal, MainWindowViewModel viewModel)
    {
        RenderSettingsVersion(window);
        Button close = Assert.IsType<Button>(modal.FindControl<Button>("CloseButton"));
        Assert.Same(close, window.FocusManager?.GetFocusedElement());
        TextBlock title = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(),
            control => control.Classes.Contains("versionPageTitle"));
        Assert.Equal(16, title.FontSize);
        Border editor = Assert.Single(modal.GetVisualDescendants().OfType<Border>(),
            control => control.Classes.Contains("versionSourceEditor"));
        Assert.Equal(new Thickness(2), editor.BorderThickness);
        Assert.True(window.TryFindResource("NfcToolBorderBrush", window.ActualThemeVariant, out object? borderBrush));
        Assert.Equal(Assert.IsType<ISolidColorBrush>(borderBrush, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(editor.BorderBrush, exactMatch: false).Color);
        TextBox path = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
        Assert.True(path.Focus(NavigationMethod.Tab));
        RenderSettingsVersion(window);
        Assert.True(window.TryFindResource("NfcAccentBrush", window.ActualThemeVariant, out object? accentBrush));
        Assert.Equal(Assert.IsType<ISolidColorBrush>(accentBrush, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(editor.BorderBrush, exactMatch: false).Color);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(viewModel.IsSettingsModalOpen);
    }
}
