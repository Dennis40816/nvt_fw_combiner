using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Reason text alone is unsaved work for close, IC switch and Reload.</summary>
    [AvaloniaTheory]
    [InlineData("close")]
    [InlineData("switch")]
    [InlineData("reload")]
    public async Task ReasonAloneRequiresDiscardConfirmation(string action)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        host.Model.Reason = "Notes worth keeping";
        await host.Model.PendingValidation;
        Assert.True(host.Model.HasEdits);
        Assert.False(host.Model.CanSave);
        switch (action)
        {
            case "close":
                host.Model.CloseCommand.Execute(null);
                break;
            case "switch":
                await host.Model.SelectFileAsync("other");
                break;
            case "reload":
                await host.Model.ReloadCommand.ExecuteAsync(null);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
        Assert.True(host.Model.IsConfirmationOpen);
        host.Model.CancelConfirmationCommand.Execute(null);
        Assert.True(host.Model.IsOpen);
        Assert.Equal("demo", host.Model.OpenedIcId);
        Assert.Equal("Notes worth keeping", host.Model.Reason);
        Assert.Equal(0, host.StatePort.ReloadCalls);
    }

    /// <summary>Reason text entered before opening a document is also discarded only after confirmation.</summary>
    [AvaloniaFact]
    public async Task ClosingBeforeOpeningAFileConfirmsAndDiscardsReason()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        host.Model.Reason = "Unassigned notes";
        host.Model.CloseCommand.Execute(null);
        Assert.True(host.Model.IsConfirmationOpen);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.False(host.Model.IsOpen);
        Assert.False(host.Model.HasEdits);
        Assert.Empty(host.Model.Reason);
    }

    /// <summary>Switching IC first confirms a draft and opens the new document only after acceptance.</summary>
    [AvaloniaFact]
    public async Task SwitchingIcConfirmsBeforeOpeningAnotherDocument()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        IcFileEditResult.Opened opened = Assert.IsType<IcFileEditResult.Opened>(
            await host.Port.OpenAsync("demo", TestContext.Current.CancellationToken));
        host.Port.OpenResult = new IcFileEditResult.Opened(opened.Document with { IcId = "other" });
        await host.Model.SelectFileAsync("other");
        Assert.True(host.Model.IsConfirmationOpen);
        Assert.Equal("demo", host.Model.OpenedIcId);
        Assert.Equal("002000", host.Model.Fields["size-0"].Draft);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("other", host.Model.OpenedIcId);
        Assert.False(host.Model.HasEdits);
    }

    /// <summary>Reload uses the state session once, after acceptance, before opening its document.</summary>
    [AvaloniaFact]
    public async Task ReloadCallsTheStateSessionAfterConfirmation()
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync();
        await host.OpenAsync();
        await host.EditAsync();
        host.Session.QueueReload(host.Session.Current with { Files = [host.Session.Current.Files[0]] });
        await host.Model.ReloadCommand.ExecuteAsync(null);
        Assert.Equal(0, host.StatePort.ReloadCalls);
        await host.Model.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(1, host.StatePort.ReloadCalls);
        Assert.Equal("demo", Assert.Single(host.Model.Files).Id);
        Assert.False(host.Model.HasEdits);
    }

    /// <summary>A field restore keeps Reason even when no other scalar draft remains.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FieldRestoreKeepsReasonAndFileRestoreWarnsAboutUnsavedEdits(bool chinese)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(chinese: chinese);
        await host.OpenAsync();
        await host.EditAsync();
        await host.Model.SaveCommand.ExecuteAsync(null);
        host.Model.Reason = "Keep this explanation";
        await host.Model.PendingValidation;
        await host.Model.RestoreFieldAsync("size-0");
        Assert.Equal("001000", host.Model.Fields["size-0"].Draft);
        Assert.Equal("Keep this explanation", host.Model.Reason);
        host.Model.RestoreFileCommand.Execute(null);
        Assert.Equal(chinese ? "還原內建值並捨棄尚未儲存的變更？"
            : "Restore built-in values and discard unsaved edits?", host.Model.Confirmation);
        Assert.Equal(0, host.Port.RestoreFiles);
    }

    /// <summary>Changing the shell language preserves the draft and revalidates it through the port.</summary>
    [AvaloniaFact]
    public async Task SwitchingLanguageKeepsDraftAndReason()
    {
        var shell = new MainWindowViewModel("1.3.0", "1.3.0", ShellLanguage.English, EditorServices());
        using IcFileEditorViewModel editor = Assert.IsType<IcFileEditorViewModel>(shell.IcFileEditor);
        editor.Activate();
        await editor.SelectFileAsync("demo");
        editor.Fields["size-0"].Draft = "2000";
        editor.Reason = "Retain across languages";
        await editor.PendingValidation;
        foreach (string language in new[] { "Traditional Chinese", "English" })
        {
            shell.SelectedLanguage = language;
            await editor.PendingValidation;
            Assert.Equal("2000", editor.Fields["size-0"].Draft);
            Assert.Equal("Retain across languages", editor.Reason);
            Assert.Equal(language == "English" ? "Size" : "大小", editor.Fields["size-0"].Label);
            Assert.True(editor.CanSave);
        }
    }

    /// <summary>The actual main window asks before losing either a scalar draft or Reason alone.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MainWindowCloseConfirmsUnsavedIcText(bool reasonOnly)
    {
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            EditorServices(), ShellPreferenceSnapshot.Default);
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        Assert.False(shell.HasSelectedFiles);
        shell.OpenSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        IcFileEditorViewModel editor = Assert.IsType<IcFileEditorViewModel>(shell.IcFileEditor);
        editor.OpenCommand.Execute(null);
        await editor.SelectFileAsync("demo");
        if (!reasonOnly)
        {
            editor.Fields["size-0"].Draft = "2000";
        }
        editor.Reason = "Do not lose this";
        await editor.PendingValidation;
        window.Close();
        Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        Assert.True(shell.Navigation.IsNavigationClearConfirmationOpen);
        Assert.Contains("IC file editor", shell.Navigation.ConfirmationDetail, StringComparison.Ordinal);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        NavigationClearConfirmationModal confirmation = Assert.Single(window.GetVisualDescendants()
            .OfType<NavigationClearConfirmationModal>());
        Assert.True(confirmation.IsEffectivelyVisible);
        Assert.Same(confirmation.FindControl<Button>("CancelButton"), window.FocusManager.GetFocusedElement());
        shell.Navigation.CancelNavigationClearCommand.Execute(null);
        Assert.Equal("Do not lose this", editor.Reason);
        Assert.Equal(reasonOnly ? "001000" : "2000", editor.Fields["size-0"].Draft);
        window.Close();
        shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
        await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private static PresentationHostServices EditorServices()
    {
        PresentationHostServices source = PresentationTestHost.CreateServices("1.3.0");
        return new PresentationHostServices(source.Composition, source.FileReveal, source.SupportMatrix,
            source.SystemInformation, source.SystemDiagnosticsExporter, source.RawBinaryEditorFileSessions,
            source.CanonicalCatalogLoader, source.ExternalEnvironmentLoader, source.LocalFiles, source.LocalStateDirectory,
            null, null, null, icFileStateSession: new FakeIcFileStateSession(), icFileEditor: new FakeIcFileEditor());
    }
}
