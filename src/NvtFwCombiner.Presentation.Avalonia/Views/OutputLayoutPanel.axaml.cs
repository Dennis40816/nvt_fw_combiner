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
    public OutputLayoutPanel()
    {
        InitializeComponent();
        _presenter = new(this);
    }

    internal OutputLayoutPanelModel? Model { get => GetValue(ModelProperty); set => SetValue(ModelProperty, value); }

    internal void SelectInput(string slot)
    {
        _presenter.SelectInput(slot);
    }
    /// <summary>Gets or sets the shell localization bundle; English is the default.</summary>
    public object? Labels { get => GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }
    /// <summary>Gets or sets reduced motion. When enabled, disclosures and highlights change immediately.</summary>
    public bool ReducedMotion { get => GetValue(ReducedMotionProperty); set => SetValue(ReducedMotionProperty, value); }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        Classes.Set("reducedMotion", ReducedMotion);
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
        if (change.Property == ModelProperty || change.Property == SelectedIssueRangesProperty) { _presenter.RefreshIssueSelection(); }
    }
}
