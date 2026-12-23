// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The running shell asks before unsaved Hex Editor edits are discarded.</summary>
public sealed class HexEditorDiscardConfirmationTests
{
    /// <summary>Replacing or clearing a dirty document waits for the answer given on the shared dialog.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task DirtyDocumentChangesOnlyAfterDiscardIsChosen(bool clear, bool discard)
    {
        using var workspace = TempWorkspace.Create("hex-shell-discard");
        string source = workspace.Write("source.bin", [0x10]);
        string next = workspace.Write("next.bin", [0x20]);
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Show();
        await AwaitHistoryReadyAsync(window);
        try
        {
            HexEditorWorkspaceViewModel editor = await OpenDirtyDocumentAsync(shell, source);

            Task change = clear
                ? editor.ClearCommand.ExecuteAsync(null)
                : editor.LoadFromSelectionAsync(editor.BeginSourceSelection(), next, TestContext.Current.CancellationToken);
            (Button cancel, Button confirm) = FindDialogButtons(window);

            Assert.False(change.IsCompleted);
            Assert.Equal(editor.Text.HexEditorDiscardTitle, shell.Navigation.ConfirmationTitle);
            Assert.Equal(editor.Text.HexEditorDiscardDetail, shell.Navigation.ConfirmationDetail);
            Assert.Equal(editor.Text.HexEditorDiscardCancelLabel, cancel.Content);
            Assert.Equal(editor.Text.HexEditorDiscardConfirmLabel, confirm.Content);
            Assert.Contains("danger", confirm.Classes);
            Assert.DoesNotContain("primary", confirm.Classes);
            Assert.True(cancel.IsFocused);
            Assert.DoesNotContain(
                window.GetVisualDescendants().OfType<NavigationClearConfirmationModal>().Single()
                    .GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == shell.Navigation.NavigationClearRoute);

            Press(window, discard ? confirm : cancel);
            await change.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
            Assert.True(shell.IsHexEditorVisible);
            Assert.Equal(!discard, editor.HasUnsavedChanges);
            Assert.Equal(!discard ? source : clear ? null : next, editor.SourcePath);
            Assert.Equal(!discard || !clear, editor.HasDocument);
        }
        finally
        {
            await CloseAndFlushAsync(window);
        }
    }

    /// <summary>Exit replaces a pending discard question, keeps the edits and asks only once.</summary>
    [AvaloniaFact]
    public async Task ExitReplacesPendingDiscardQuestionWithoutAskingTwice()
    {
        using var workspace = TempWorkspace.Create("hex-shell-discard-exit");
        string source = workspace.Write("source.bin", [0x10]);
        string next = workspace.Write("next.bin", [0x20]);
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        await AwaitHistoryReadyAsync(window);
        try
        {
            HexEditorWorkspaceViewModel editor = await OpenDirtyDocumentAsync(shell, source);
            Task change = editor.LoadFromSelectionAsync(editor.BeginSourceSelection(), next, TestContext.Current.CancellationToken);

            window.Close();
            Dispatcher.UIThread.RunJobs();
            await change.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.True(shell.Navigation.IsExitConfirmationOpen);
            Assert.Equal(shell.Text.ExitTitle, shell.Navigation.ConfirmationTitle);
            Assert.Equal(source, editor.SourcePath);
            Assert.True(editor.HasUnsavedChanges);

            (_, Button exit) = FindDialogButtons(window);
            Press(window, exit);
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        }
        finally
        {
            if (!closed.Task.IsCompleted)
            {
                await CloseAndFlushAsync(window);
            }
        }
    }

    internal static async Task<HexEditorWorkspaceViewModel> OpenDirtyDocumentAsync(MainWindowViewModel shell, string path)
    {
        shell.ShowHexEditorCommand.Execute(null);
        HexEditorWorkspaceViewModel editor = shell.HexEditorWorkspace;
        await editor.LoadAsync(path, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        Assert.True(editor.HasUnsavedChanges);
        Dispatcher.UIThread.RunJobs();
        return editor;
    }

    internal static (Button Cancel, Button Accept) FindDialogButtons(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        NavigationClearConfirmationModal dialog = Assert.Single(window.GetVisualDescendants().OfType<NavigationClearConfirmationModal>());
        Assert.True(dialog.IsEffectivelyVisible);
        Button cancel = dialog.FindControl<Button>("CancelButton")!;
        return (cancel, Assert.Single(dialog.GetVisualDescendants().OfType<Button>(), button => button != cancel));
    }

    internal static void Press(MainWindow window, Button button)
    {
        Assert.True(button.IsFocused || button.Focus(NavigationMethod.Tab));
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        if (window.IsVisible)
        {
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        }
        Dispatcher.UIThread.RunJobs();
    }
}
