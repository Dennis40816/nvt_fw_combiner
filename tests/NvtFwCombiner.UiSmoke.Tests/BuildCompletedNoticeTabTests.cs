using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Completed-output actions participate in the page's ordinary keyboard navigation.</summary>
public sealed class BuildCompletedNoticeTabTests
{
    /// <summary>The notice preserves focus and permits Tab in both directions through the surrounding page.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TabReachesVisibleCompletedActionsAndReturnsToThePage(bool hasAdditionalOutput)
    {
        MainWindowViewModel viewModel = await PresentationTestHost.CreateViewModelAsync(
            TestContext.Current.CancellationToken);
        string outputPath = Path.Combine(Path.GetTempPath(), "completed-tab", "output.bin");
        string additionalPath = Path.Combine(Path.GetTempPath(), "completed-tab", "a.bin");
        CompositionRunResult source = CreateHistoricalReplaceInspectionResult();
        CompositionRunResult completed = CloneRunResult(source, outputPath, source.Report,
            deliveryArtifacts: hasAdditionalOutput
                ? [new CompositionDeliveryArtifact("ab-a-flashcode", additionalPath, "a.bin",
                    0x40000, new ByteRange(0, 0x40000), "a-hash")]
                : [],
            isDeliveryComplete: true);
        BuildCompletedNotice notice = new BuildCompletedNotice { DataContext = viewModel };
        Button before = new Button { Content = "Page before" };
        Button after = new Button { Content = "Page after" };
        StackPanel host = new StackPanel { Children = { before, notice, after } };
        Window window = new Window { Width = 800, Height = 700, Content = host };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(notice.IsEffectivelyVisible);
            Assert.True(before.Focus(NavigationMethod.Tab));
            Assert.True(viewModel.TryShowBuildCompleted(completed, build: true));
            Dispatcher.UIThread.RunJobs();
            Assert.True(notice.IsEffectivelyVisible);
            Assert.Same(before, window.FocusManager?.GetFocusedElement());
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(notice));
            Button[] buttons = [.. notice.GetVisualDescendants().OfType<Button>()];
            Assert.Equal(4, buttons.Length);
            Assert.DoesNotContain(buttons, button => button.Classes.Contains("primary"));
            Button output = Assert.Single(buttons, button => button.Classes.Contains("fileRevealAction") &&
                ReferenceEquals(button.Command, viewModel.BuildResult.RevealOutputCommand));
            Button additional = Assert.Single(buttons, button =>
                ReferenceEquals(button.Command, viewModel.RevealFileCommand));
            Button folder = Assert.Single(buttons, button => button.Classes.Contains("secondary") &&
                ReferenceEquals(button.Command, viewModel.BuildResult.RevealOutputCommand));
            Assert.Same(output.Command, folder.Command);
            Assert.Equal(viewModel.Text.BuildCompletedOpenFolderLabel, AutomationProperties.GetName(folder));
            Assert.Equal(viewModel.Text.BuildCompletedOpenFolderLabel, folder.Content);
            Assert.Contains("secondary", folder.Classes);
            Button close = Assert.Single(buttons, button =>
                ReferenceEquals(button.Command, viewModel.BuildResult.CloseCommand));
            Assert.Equal("output.bin", output.Content);
            Assert.Equal(outputPath, output.Tag);
            Assert.Contains("closeButton", close.Classes);
            Assert.Equal(viewModel.Text.CloseLabel, AutomationProperties.GetName(close));
            Assert.Equal(hasAdditionalOutput, additional.IsEffectivelyVisible);
            Assert.Equal(hasAdditionalOutput ? additionalPath : string.Empty, additional.CommandParameter);
            Assert.Equal(hasAdditionalOutput ? "a.bin" : string.Empty, additional.Content);

            Button[] order = hasAdditionalOutput
                ? [before, close, output, additional, folder, after]
                : [before, close, output, folder, after];
            foreach (bool reverse in new[] { false, true })
            {
                foreach (Button expected in (reverse ? order.Reverse() : order.AsEnumerable()).Skip(1))
                {
                    RawInputModifiers modifiers = reverse ? RawInputModifiers.Shift : RawInputModifiers.None;
                    window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                    window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Same(expected, window.FocusManager?.GetFocusedElement());
                    Assert.True(expected.IsEffectivelyVisible);
                }
            }

            Assert.True(output.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(viewModel.BuildResult.IsOpen);
            Assert.Equal(outputPath, viewModel.BuildResult.OutputPath);
            Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
            Assert.Equal(hasAdditionalOutput, viewModel.BuildResult.HasAdditionalOutput);
            Assert.Equal(hasAdditionalOutput ? additionalPath : string.Empty, viewModel.BuildResult.AdditionalOutputPath);
            Assert.True(close.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(notice.IsEffectivelyVisible);
            Assert.False(viewModel.BuildResult.IsOpen);
            Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
        }
        finally
        {
            window.Close();
        }
    }
}
