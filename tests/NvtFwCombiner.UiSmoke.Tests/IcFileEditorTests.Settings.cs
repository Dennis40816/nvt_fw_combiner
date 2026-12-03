using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    private static void AssertEntryVisibility(MainWindowViewModel shell, bool expected)
    {
        var modal = new SettingsModal { DataContext = shell, IsOpen = true };
        var window = new Window { Width = 1280, Height = 800, DataContext = shell, Content = modal };
        foreach (string file in new[] { "SettingsVersionPageTemplate.axaml", "MainWindowPageTemplates.axaml" })
        {
            var source = new Uri($"avares://NvtFwCombiner.Presentation.Avalonia/Resources/{file}");
            window.Resources.MergedDictionaries.Add(new ResourceInclude(source) { Source = source });
        }
        foreach (string file in new[] { "MainWindowStyles.axaml", "MainWindowButtonStyles.axaml", "MainWindowVisualStyles.axaml" })
        {
            var source = new Uri($"avares://NvtFwCombiner.Presentation.Avalonia/Styles/{file}");
            window.Styles.Add(new StyleInclude(source) { Source = source });
        }
        try
        {
            shell.OpenSettingsCommand.Execute(null);
            shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Button entry = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button.Name == "IcFilesEntry");
            Assert.Equal(expected, entry.IsEffectivelyVisible);
            IcFileEditorModal editor = Assert.Single(modal.GetVisualDescendants().OfType<IcFileEditorModal>());
            Assert.False(editor.IsEffectivelyVisible);
            if (expected)
            {
                Assert.True(entry.Focus());
                entry.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(editor.IsEffectivelyVisible);
                Assert.False(modal.FindControl<Border>("SettingsSurface")!.IsEffectivelyEnabled);
                shell.IcFileEditor!.CloseCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(entry, window.FocusManager!.GetFocusedElement());
            }
        }
        finally
        {
            window.Close();
        }
    }
}
