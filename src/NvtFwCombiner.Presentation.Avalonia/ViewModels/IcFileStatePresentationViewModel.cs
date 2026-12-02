using System.ComponentModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Window-owned UI projection of the optional, current IC file publication.</summary>
internal sealed class IcFileStatePresentationViewModel : ObservableObject
{
    private readonly MainWindowViewModel _shell;
    private readonly IIcFileStateSession? _session;
    private readonly Dictionary<string, IcFileChoiceViewModel> _marks = new(StringComparer.Ordinal);
    private IcFileStateSnapshot? _snapshot;
    private bool _disposed;

    internal IcFileStatePresentationViewModel(MainWindowViewModel shell, IIcFileStateSession? session)
    {
        _shell = shell;
        _session = session;
        if (session is not null)
        {
            session.Changed += SessionChanged;
            _snapshot = session.Current;
        }
        shell.PropertyChanged += ShellChanged;
        shell.WorkflowSession.PropertyChanged += WorkflowChanged;
        RebuildChoices();
    }

    public IcFileTextResources Text => new(_shell.Text.Language);

    public IReadOnlyList<IcFileChoiceViewModel> Choices { get; private set; } = [];

    public IcFileChoiceViewModel? SelectedChoice
    {
        get => Choices.FirstOrDefault(choice => StringComparer.Ordinal.Equals(choice.IcId, _shell.WorkflowSession.SelectedIc));
        set
        {
            if (value is not null) { _shell.WorkflowSession.SelectedIc = value.IcId; }
        }
    }

    public bool IsSelectedModified => SelectedChoice?.IsUserModified == true;

    public string SelectedAccessibleName => SelectedChoice?.AccessibleName ?? _shell.WorkflowSession.SelectedIc;

    public double MatrixLabelWidth =>
        _snapshot?.Files.Any(static file => file.IsUserModified) == true ? 240 : 100;

    internal IcFileChoiceViewModel For(string icId)
    {
        if (!_marks.TryGetValue(icId, out IcFileChoiceViewModel? mark))
        {
            mark = new IcFileChoiceViewModel(icId);
            _marks.Add(icId, mark);
            mark.Update(_snapshot?.Files.FirstOrDefault(file => StringComparer.Ordinal.Equals(file.IcId, icId)), Text);
        }
        return mark;
    }

    private void SessionChanged(object? sender, IcFileStateSnapshot snapshot)
    {
        if (Dispatcher.UIThread.CheckAccess()) { Apply(_session?.Current); }
        else { Dispatcher.UIThread.Post(() => Apply(_session?.Current)); }
    }

    internal IcFileState? CaptureState(string icId)
    {
        return _session?.Current.Files.FirstOrDefault(file => StringComparer.Ordinal.Equals(file.IcId, icId));
    }

    private void Apply(IcFileStateSnapshot? snapshot)
    {
        if (_disposed) { return; }
        _snapshot = snapshot;
        foreach (IcFileChoiceViewModel mark in _marks.Values)
        {
            mark.Update(snapshot?.Files.FirstOrDefault(file => StringComparer.Ordinal.Equals(file.IcId, mark.IcId)), Text);
        }
        _shell.Settings.SupportMatrix.RefreshIcFiles(this);
        NotifySelection();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(MatrixLabelWidth));
    }

    private void WorkflowChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(WorkflowSessionPresentationViewModel.IcChoices)) { RebuildChoices(); }
        if (args.PropertyName == nameof(WorkflowSessionPresentationViewModel.SelectedIc)) { NotifySelection(); }
    }

    private void ShellChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MainWindowViewModel.Text)) { Apply(_snapshot); }
    }

    private void RebuildChoices()
    {
        Choices = [.. _shell.WorkflowSession.IcChoices.Select(For)];
        OnPropertyChanged(nameof(Choices));
        NotifySelection();
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedChoice));
        OnPropertyChanged(nameof(SelectedAccessibleName));
        OnPropertyChanged(nameof(IsSelectedModified));
    }

    internal void Detach()
    {
        if (_disposed) { return; }
        _disposed = true;
        _session?.Changed -= SessionChanged;
        _shell.PropertyChanged -= ShellChanged;
        _shell.WorkflowSession.PropertyChanged -= WorkflowChanged;
    }
}
