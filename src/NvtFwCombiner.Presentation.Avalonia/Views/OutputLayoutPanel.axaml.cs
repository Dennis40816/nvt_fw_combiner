// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Standalone layered output layout. All interaction state is UI thread only.</summary>
public sealed partial class OutputLayoutPanel : UserControl
{
    internal static readonly StyledProperty<OutputLayoutPanelModel?> ModelProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, OutputLayoutPanelModel?>(nameof(Model));
    /// <summary>Defines the existing shell text resource bundle.</summary>
    public static readonly StyledProperty<object?> LabelsProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, object?>(nameof(Labels));
    /// <summary>Defines the shell reduced-motion preference.</summary>
    public static readonly StyledProperty<bool> ReducedMotionProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, bool>(nameof(ReducedMotion));

    /// <summary>Defines optional page-owned content at the bottom of the layout card.</summary>
    public static readonly StyledProperty<Control?> FooterProperty =
        AvaloniaProperty.Register<OutputLayoutPanel, Control?>(nameof(Footer));

    /// <summary>Gets or sets the page-owned footer without changing the layout model.</summary>
    public Control? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    private readonly OutputLayoutPanelPresenter _presenter;
    private bool _rebuildPending;

    /// <summary>Creates a panel without subscribing to a page, session or service.</summary>
    public OutputLayoutPanel() : this(TimeProvider.System) { }

    internal OutputLayoutPanel(TimeProvider clock)
    {
        InitializeComponent();
        _presenter = new(this, clock);
        InitializeIssuePresentation();
    }

    internal OutputLayoutPanelModel? Model { get => GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    /// <summary>Gets or sets the shell localization bundle; English is the default.</summary>
    public object? Labels { get => GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }
    /// <summary>Gets or sets reduced motion. When enabled, disclosures and highlights change immediately.</summary>
    public bool ReducedMotion { get => GetValue(ReducedMotionProperty); set => SetValue(ReducedMotionProperty, value); }
    /// <summary>Raised by the explicit Issues action, with the existing coverage segment as context.</summary>
    public event EventHandler<OutputLayoutIssueRequestedEventArgs>? IssueRequested;

    internal void RequestIssue(MemoryCoverageSegmentViewModel segment)
    {
        IssueRequested?.Invoke(this, new(segment));
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (_presenter is null) { return; }
        if (change.Property == ModelProperty || change.Property == LabelsProperty)
        {
            if (Model is not { CanShowMap: true })
            {
                _presenter.Rebuild();
            }
            else if (!_rebuildPending)
            {
                _rebuildPending = true;
                Dispatcher.UIThread.Post(() =>
                {
                    _rebuildPending = false;
                    if (Model is { CanShowMap: true }) { _presenter.Rebuild(); }
                }, DispatcherPriority.Render);
            }
        }
        else if (change.Property == IssueSnapshotProperty) { _presenter.RefreshIssueText(); }
        if (change.Property == ModelProperty || change.Property == SelectedIssueRangesProperty) { RefreshIssueHighlights(); }
        if (change.Property == ReducedMotionProperty) { _presenter.RefreshMotion(); }
    }
}

/// <summary>Host routing context for an explicit Issues navigation request.</summary>
public sealed class OutputLayoutIssueRequestedEventArgs : EventArgs
{
    internal OutputLayoutIssueRequestedEventArgs(MemoryCoverageSegmentViewModel segment)
    {
        Segment = segment;
    }
    internal MemoryCoverageSegmentViewModel Segment { get; }
    /// <summary>Gets the existing profile-owned region identifier, when present.</summary>
    public string? RegionId => Segment.RegionId;
    /// <summary>Gets the existing input slot identifier, when present.</summary>
    public string? SourceSlotId => Segment.SourceSlotId;
}
