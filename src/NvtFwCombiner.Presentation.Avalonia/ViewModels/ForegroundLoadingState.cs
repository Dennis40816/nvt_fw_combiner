using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>
/// Presentation-owned state for one foreground operation without inventing progress that its owner did not report.
/// </summary>
internal sealed class ForegroundLoadingState : ObservableObject
{
    private static readonly string[] PublishedPropertyNames =
    [
        nameof(Title), nameof(Detail), nameof(ShowsDetail), nameof(HiddenDetail), nameof(RetryLabel), nameof(CancelLabel),
        nameof(Progress), nameof(IsVisible), nameof(IsRunning), nameof(IsReducedMotionEnabled),
        nameof(HasDeterminateProgress), nameof(ProgressPercentLabel), nameof(ShouldAnimate),
        nameof(CanRetry), nameof(CanCancel), nameof(IsExpanded), nameof(IsCollapsed), nameof(CanCollapse),
    ];
    private ForegroundLoadingPhase _phase;
    private ShellLanguage _language;
    internal ForegroundLoadingState(Func<Task>? retry = null, Func<Task>? cancel = null)
    {
        RetryCommand = retry is null ? null : new AsyncRelayCommand(retry);
        CancelCommand = cancel is null ? null : new AsyncRelayCommand(cancel);
        CollapseCommand = new RelayCommand(() => SetCollapsed(true), () => CanCollapse);
        ExpandCommand = new RelayCommand(() => SetCollapsed(false), () => IsCollapsed);
    }

    public IAsyncRelayCommand? RetryCommand { get; }
    public IAsyncRelayCommand? CancelCommand { get; }
    public IRelayCommand CollapseCommand { get; }
    public IRelayCommand ExpandCommand { get; }
    public string Title { get; private set; } = string.Empty;
    public string Detail { get; private set; } = string.Empty;
    /// <summary>False when the failed inputs already show the reason.</summary>
    public bool ShowsDetail { get; private set; } = true;
    public string? HiddenDetail { get; private set; }
    public string RetryLabel { get; private set; } = string.Empty;
    public string CancelLabel { get; private set; } = string.Empty;
    public string InspectionStatusCollapseLabel => ShellTextResources.For(_language).Get("InspectionStatusCollapseLabel");
    public string InspectionStatusOpenLabel => ShellTextResources.For(_language).Get("InspectionStatusOpenLabel");
    public double? Progress { get; private set; }
    public bool IsVisible => _phase != ForegroundLoadingPhase.Hidden;
    public bool IsExpanded => IsVisible && !IsCollapsed;
    public bool IsCollapsed { get; private set; }
    public bool CanCollapse => _phase == ForegroundLoadingPhase.Failed && !IsCollapsed;
    public bool IsRunning => _phase == ForegroundLoadingPhase.Running;
    public bool IsReducedMotionEnabled { get; private set; }
    public bool HasDeterminateProgress => Progress.HasValue;
    public string ProgressPercentLabel => Progress is { } progress
        ? string.Create(CultureInfo.CurrentCulture, $"{progress * 100:0}%")
        : string.Empty;
    public bool ShouldAnimate => IsRunning && !IsReducedMotionEnabled;
    public bool CanRetry => _phase == ForegroundLoadingPhase.Failed && !string.IsNullOrWhiteSpace(RetryLabel);
    public bool CanCancel => IsVisible && !string.IsNullOrWhiteSpace(CancelLabel);
    public string AccessibleStatus { get; private set; } = string.Empty;

    public void Begin(
        string title,
        string detail,
        double? progress = null,
        string cancelLabel = "")
    {
        HiddenDetail = null;
        Show(ForegroundLoadingPhase.Running, title, detail, progress, string.Empty, cancelLabel, showsDetail: true);
    }

    public void ReportProgress(double progress, string detail, bool announce = true)
    {
        if (!IsRunning)
        {
            throw new InvalidOperationException("Determinate progress requires an active foreground operation.");
        }
        ValidateProgress(progress);
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);
        bool changed = Progress != progress || Detail != detail;
        Progress = progress;
        Detail = detail;
        Publish(announce && changed);
    }

    public void Fail(
        string title,
        string detail,
        string retryLabel = "",
        string cancelLabel = "",
        bool showsDetail = true,
        string? diagnostic = null)
    {
        HiddenDetail = diagnostic;
        Show(ForegroundLoadingPhase.Failed, title, detail, null, retryLabel, cancelLabel, showsDetail);
    }

    private void Show(ForegroundLoadingPhase phase, string title, string detail, double? progress,
        string retryLabel, string cancelLabel, bool showsDetail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);
        ValidateProgress(progress);
        bool announce = _phase != phase || Title != title || Detail != detail || Progress != progress;
        IsCollapsed = IsCollapsed && _phase == phase && phase == ForegroundLoadingPhase.Failed;
        _phase = phase;
        Title = title;
        Detail = detail;
        ShowsDetail = showsDetail;
        Progress = progress;
        RetryLabel = retryLabel ?? string.Empty;
        CancelLabel = cancelLabel ?? string.Empty;
        Publish(announce);
    }

    public void Complete()
    {
        _phase = ForegroundLoadingPhase.Hidden;
        IsCollapsed = false;
        HiddenDetail = null;
        ShowsDetail = true;
        RetryLabel = string.Empty;
        CancelLabel = string.Empty;
        Progress = null;
        Publish(announce: false);
    }

    internal void ApplyLanguage(ShellLanguage language)
    {
        _language = language;
        Notify(nameof(InspectionStatusCollapseLabel));
        Notify(nameof(InspectionStatusOpenLabel));
    }

    public void SetReducedMotion(bool enabled)
    {
        if (IsReducedMotionEnabled != enabled)
        {
            IsReducedMotionEnabled = enabled;
            Publish(announce: false);
        }
    }

    private void SetCollapsed(bool collapsed)
    {
        if (collapsed ? CanCollapse : IsCollapsed)
        {
            IsCollapsed = collapsed;
            Publish(announce: false);
        }
    }

    private static void ValidateProgress(double? progress)
    {
        if (progress is < 0 or > 1 || double.IsNaN(progress ?? 0))
        {
            throw new ArgumentOutOfRangeException(nameof(progress), progress, "Progress must be between 0 and 1.");
        }
    }

    private void Publish(bool announce)
    {
        if (announce)
        {
            string heading = HasDeterminateProgress ? $"{Title} {ProgressPercentLabel}" : Title;
            AccessibleStatus = string.IsNullOrWhiteSpace(Detail) ? heading : $"{heading} — {Detail}";
        }
        foreach (string propertyName in PublishedPropertyNames)
        {
            Notify(propertyName);
        }
        PresentationObserver.Invoke(CollapseCommand.NotifyCanExecuteChanged);
        PresentationObserver.Invoke(ExpandCommand.NotifyCanExecuteChanged);
        if (announce)
        {
            Notify(nameof(AccessibleStatus));
        }
    }

    private void Notify(string propertyName)
    {
        PresentationObserver.Invoke(() => OnPropertyChanged(propertyName));
    }

    private enum ForegroundLoadingPhase { Hidden, Running, Failed }
}
