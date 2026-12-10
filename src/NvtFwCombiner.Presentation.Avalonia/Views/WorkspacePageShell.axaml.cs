using Avalonia;
using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Owns the shared header, input and output column arrangement without replacing the page data context.</summary>
public sealed partial class WorkspacePageShell : Grid
{
    /// <summary>Defines <see cref="Header"/>.</summary>
    public static readonly StyledProperty<WorkflowPageHeader?> HeaderProperty =
        AvaloniaProperty.Register<WorkspacePageShell, WorkflowPageHeader?>(nameof(Header));

    /// <summary>Defines <see cref="Settings"/>.</summary>
    public static readonly StyledProperty<Control?> SettingsProperty =
        AvaloniaProperty.Register<WorkspacePageShell, Control?>(nameof(Settings));

    /// <summary>Defines <see cref="Input"/>.</summary>
    public static readonly StyledProperty<Control?> InputProperty =
        AvaloniaProperty.Register<WorkspacePageShell, Control?>(nameof(Input));

    /// <summary>Defines <see cref="Output"/>.</summary>
    public static readonly StyledProperty<Control?> OutputProperty =
        AvaloniaProperty.Register<WorkspacePageShell, Control?>(nameof(Output));

    /// <summary>Creates the shared page layout.</summary>
    public WorkspacePageShell()
    {
        InitializeComponent();
    }

    /// <summary>The page's existing header bindings and optional actions.</summary>
    public WorkflowPageHeader? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>Page-specific settings between the header and inputs.</summary>
    public Control? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    /// <summary>The page-specific authoring content.</summary>
    public Control? Input
    {
        get => GetValue(InputProperty);
        set => SetValue(InputProperty, value);
    }

    /// <summary>The existing output panel and page-specific findings or footer.</summary>
    public Control? Output
    {
        get => GetValue(OutputProperty);
        set => SetValue(OutputProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == HeaderProperty || change.Property == SettingsProperty ||
            change.Property == InputProperty || change.Property == OutputProperty)
        {
            // Keep the original controls as direct children: attached layout properties, focus order and
            // container-query styles retain their existing targets without a presentation wrapper.
            if (change.OldValue is Control previous)
            {
                _ = Children.Remove(previous);
            }
            if (change.NewValue is Control current)
            {
                Children.Add(current);
            }
        }
    }
}
