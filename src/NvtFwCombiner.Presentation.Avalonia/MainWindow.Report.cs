using Avalonia.Interactivity;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    private const long MaximumStandaloneReportBytes = 10L * 1024 * 1024;
    private const double ReportToastFadeStep = 0.12;

    private void LoadReportJsonButton_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => LoadReportJsonAsync(sender as Control, StorageProvider));
    }

    internal Task LoadReportJsonAsync(Control? trigger, IStorageProvider storageProvider)
    {
        Task work = LoadReportJsonCoreAsync(trigger, storageProvider, _startupLoadCancellation.Token);
        ObserveSessionTask(work);
        return work;
    }

    private async Task LoadReportJsonCoreAsync(
        Control? trigger,
        IStorageProvider storageProvider,
        CancellationToken sessionToken)
    {
        if (ClosePhase != WindowClosePhase.Open || sessionToken.IsCancellationRequested ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }
        ReportPresentationViewModel reports = viewModel.Reports;
        long generation = reports.BeginReportProjection();
        using var contextCancellation = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
        void InvalidateContext(object? sender, EventArgs e)
        {
            contextCancellation.Cancel();
        }
        void ModalChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MessageCenterViewModel.IsOpen))
            {
                contextCancellation.Cancel();
            }
        }
        bool IsContextCurrent()
        {
            return !contextCancellation.IsCancellationRequested &&
                ClosePhase == WindowClosePhase.Open && ReferenceEquals(DataContext, viewModel) &&
                ReferenceEquals(viewModel.Reports, reports);
        }
        DataContextChanged += InvalidateContext;
        viewModel.MessageCenter.PropertyChanged += ModalChanged;
        try
        {
            IReadOnlyList<IStorageFile> files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = viewModel.Text.Get("LoadRunReportTitle"),
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(viewModel.Text.Get("RunReportJsonFileType"))
                {
                    Patterns = ["*.json"],
                    MimeTypes = ["application/json"],
                },
            ],
            });

            if (!IsContextCurrent() || !reports.IsCurrentReportProjection(generation) || files.Count == 0)
            {
                return;
            }

            IStorageFile file = files[0];
            ReportPublicationResult result = await reports.LoadReportFileAsync(
                token => _hostServices.LocalFiles.ReadTextAsync(
                    _ => new ValueTask<Stream>(file.OpenReadAsync()),
                    MaximumStandaloneReportBytes,
                    token),
                file.Name,
                contextCancellation.Token);
            if (IsContextCurrent() && result.Outcome == ReportPublicationOutcome.Published && viewModel.MessageCenter.IsOpen)
            {
                viewModel.Reports.ShowReportCommand.Execute(null);
            }
        }
        catch (OperationCanceledException) when (contextCancellation.IsCancellationRequested)
        {
            // Window shutdown or a dismissed/replaced picker context owns cancellation.
        }
        catch (Exception exception)
        {
            if (IsContextCurrent())
            {
                viewModel.Reports.NotifyReportLoadFailed(exception.Message);
            }
        }
        finally
        {
            DataContextChanged -= InvalidateContext;
            viewModel.MessageCenter.PropertyChanged -= ModalChanged;
            if (IsContextCurrent() &&
                trigger is { IsEffectivelyVisible: true } && !viewModel.Reports.IsReportModalOpen)
            {
                _ = trigger.Focus();
            }
        }
    }

    internal static async Task ApplyStartupReportAsync(
        MainWindowViewModel viewModel,
        ILocalFileStore reportFiles,
        UiLaunchOptions launchOptions,
        Action<long, long> progress,
        CancellationToken cancellationToken)
    {
        ReportPresentationViewModel reports = viewModel.Reports;
        string? terminalDiagnostic = null;
        if (launchOptions.Issues.Count > 0)
        {
            terminalDiagnostic = string.Join(Environment.NewLine, launchOptions.Issues);
            reports.LoadReportError(viewModel.Text.Get("ReportStartupArguments"), terminalDiagnostic, "report-startup");
        }

        if (launchOptions.ReportPath is { } reportPath)
        {
            RequireStartupPublication(await reports.LoadReportFileAsync(
                token => reportFiles.ReadTextAsync(reportPath, MaximumStandaloneReportBytes, token,
                    update => ReportStartupFileProgress(progress, update, token)),
                Path.GetFileName(reportPath), cancellationToken));
        }

        if (launchOptions.OpenReport)
        {
            if (reports.ShowReportCommand.CanExecute(null))
            {
                reports.ShowReportCommand.Execute(null);
            }
            else
            {
                terminalDiagnostic = UiLaunchOptions.MissingReportMessage;
                reports.LoadReportError(viewModel.Text.Get("ReportStartupArguments"), terminalDiagnostic, "report-startup");
            }
        }

        if (terminalDiagnostic is not null)
        {
            throw new InvalidOperationException(terminalDiagnostic);
        }
    }

    internal static void RequireStartupPublication(ReportPublicationResult result)
    {
        switch (result.Outcome)
        {
            case ReportPublicationOutcome.Published:
                return;
            case ReportPublicationOutcome.Superseded:
                throw new ShellPreloadSupersededException();
            case ReportPublicationOutcome.Failed:
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.Diagnostic)
                    ? "Report publication returned an empty failure diagnostic."
                    : result.Diagnostic);
            case ReportPublicationOutcome.Unknown:
            default:
                throw new InvalidOperationException("Report publication returned an invalid terminal result.");
        }
    }

    private static void ReportStartupFileProgress(
        Action<long, long> progress,
        LocalFileReadProgress update,
        CancellationToken cancellationToken)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            progress(update.BytesRead, update.TotalBytes);
            return;
        }
        Dispatcher.UIThread.InvokeAsync(
            () => progress(update.BytesRead, update.TotalBytes),
            DispatcherPriority.Background,
            cancellationToken).GetAwaiter().GetResult();
    }

    private static void ApplyLaunchPage(MainWindowViewModel viewModel, UiLaunchOptions launchOptions)
    {
        IRelayCommand? command = launchOptions.Page switch
        {
            ShellPage.Home => viewModel.ShowHomeCommand,
            ShellPage.Merge => viewModel.ShowMergeCommand,
            ShellPage.Replace => viewModel.ShowReplaceCommand,
            ShellPage.HexEditor => viewModel.ShowHexEditorCommand,
            _ => null,
        };
        command?.Execute(null);

        if (launchOptions.OpenSettings)
        {
            viewModel.OpenSettingsCommand.Execute(null);
        }
    }

    private void ReportToastHoldTimer_OnTick(object? sender, EventArgs e)
    {
        _reportToastHoldTimer.Stop();
        _reportToastFadeTimer.Start();
    }

    private void ReportToastFadeTimer_OnTick(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel &&
            viewModel.Reports.HasReportToast)
        {
            double nextOpacity = viewModel.Reports.ReportToastOpacity - ReportToastFadeStep;
            if (nextOpacity <= 0)
            {
                _reportToastFadeTimer.Stop();
                if (viewModel.Reports.DismissReportToastCommand.CanExecute(null))
                {
                    viewModel.Reports.DismissReportToastCommand.Execute(null);
                }

                return;
            }

            viewModel.Reports.SetReportToastOpacity(nextOpacity);
        }
        else
        {
            _reportToastFadeTimer.Stop();
        }
    }
}
