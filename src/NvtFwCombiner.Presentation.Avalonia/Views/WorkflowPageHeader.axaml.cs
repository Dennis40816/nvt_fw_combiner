using Avalonia;
using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Owns the responsive title, mode selector and evidence arrangement for workflow pages.</summary>
public sealed partial class WorkflowPageHeader : UserControl
{
    /// <summary>Defines <see cref="Title"/>.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, string?>(nameof(Title));

    /// <summary>Defines <see cref="Subtitle"/>.</summary>
    public static readonly StyledProperty<string?> SubtitleProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, string?>(nameof(Subtitle));

    /// <summary>Defines <see cref="ModeLabel"/>.</summary>
    public static readonly StyledProperty<string?> ModeLabelProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, string?>(nameof(ModeLabel));

    /// <summary>Defines <see cref="ModeTooltip"/>.</summary>
    public static readonly StyledProperty<string?> ModeTooltipProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, string?>(nameof(ModeTooltip));

    /// <summary>Defines <see cref="ModeChoices"/>.</summary>
    public static readonly StyledProperty<IEnumerable<string>?> ModeChoicesProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, IEnumerable<string>?>(nameof(ModeChoices));

    /// <summary>Defines <see cref="SelectedMode"/>.</summary>
    public static readonly StyledProperty<string?> SelectedModeProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, string?>(nameof(SelectedMode));

    /// <summary>Defines <see cref="Evidence"/>.</summary>
    public static readonly StyledProperty<object?> EvidenceProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, object?>(nameof(Evidence));

    /// <summary>Defines <see cref="Actions"/>.</summary>
    public static readonly StyledProperty<Control?> ActionsProperty =
        AvaloniaProperty.Register<WorkflowPageHeader, Control?>(nameof(Actions));

    /// <summary>Creates the shared header without replacing the workflow data context.</summary>
    public WorkflowPageHeader()
    {
        InitializeComponent();
        ActionsHost.IsVisible = Actions is not null;
    }

    /// <summary>The existing page title.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The existing page subtitle.</summary>
    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>The localized mode label and accessible selector name.</summary>
    public string? ModeLabel
    {
        get => GetValue(ModeLabelProperty);
        set => SetValue(ModeLabelProperty, value);
    }

    /// <summary>The page's existing mode tooltip.</summary>
    public string? ModeTooltip
    {
        get => GetValue(ModeTooltipProperty);
        set => SetValue(ModeTooltipProperty, value);
    }

    /// <summary>The workflow's stable visible mode collection.</summary>
    public IEnumerable<string>? ModeChoices
    {
        get => GetValue(ModeChoicesProperty);
        set => SetValue(ModeChoicesProperty, value);
    }

    /// <summary>The workflow mode, bound in both directions by the page.</summary>
    public string? SelectedMode
    {
        get => GetValue(SelectedModeProperty);
        set => SetValue(SelectedModeProperty, value);
    }

    /// <summary>The shared evidence projection supplied by the workflow.</summary>
    public object? Evidence
    {
        get => GetValue(EvidenceProperty);
        set => SetValue(EvidenceProperty, value);
    }

    /// <summary>Optional page-specific actions following the mode selector in focus order.</summary>
    public Control? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == ActionsProperty && ActionsHost is not null)
        {
            ActionsHost.IsVisible = Actions is not null;
        }
    }
}
