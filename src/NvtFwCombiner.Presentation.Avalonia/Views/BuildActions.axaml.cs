using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>
/// The floating View file and Build actions shared by every Merge mode and Replace. A host passes only
/// what differs between pages; its data context is the shell view model. The host's name tells the
/// pages apart, because the parts keep the same names everywhere.
/// </summary>
public sealed partial class BuildActions : UserControl
{
    /// <summary>Defines <see cref="CanBuild"/>.</summary>
    public static readonly StyledProperty<bool> CanBuildProperty =
        AvaloniaProperty.Register<BuildActions, bool>(nameof(CanBuild));

    /// <summary>Defines <see cref="ReadinessStatus"/>.</summary>
    public static readonly StyledProperty<string?> ReadinessStatusProperty =
        AvaloniaProperty.Register<BuildActions, string?>(nameof(ReadinessStatus));

    /// <summary>Defines <see cref="Notice"/>.</summary>
    public static readonly StyledProperty<string?> NoticeProperty =
        AvaloniaProperty.Register<BuildActions, string?>(nameof(Notice));

    /// <summary>Defines <see cref="IsNoticeVisible"/>.</summary>
    public static readonly StyledProperty<bool> IsNoticeVisibleProperty =
        AvaloniaProperty.Register<BuildActions, bool>(nameof(IsNoticeVisible));

    /// <summary>Defines <see cref="HasBlocker"/>.</summary>
    public static readonly StyledProperty<bool> HasBlockerProperty =
        AvaloniaProperty.Register<BuildActions, bool>(nameof(HasBlocker));

    /// <summary>Defines <see cref="BlockerText"/>.</summary>
    public static readonly StyledProperty<string?> BlockerTextProperty =
        AvaloniaProperty.Register<BuildActions, string?>(nameof(BlockerText));

    /// <summary>Defines <see cref="BlockerCard"/>.</summary>
    public static readonly StyledProperty<object?> BlockerCardProperty =
        AvaloniaProperty.Register<BuildActions, object?>(nameof(BlockerCard));

    /// <summary>Creates the shared actions.</summary>
    public BuildActions()
    {
        InitializeComponent();
        BlockerDetails.DataContext = BlockerCard;
    }

    /// <summary>Requests Build with the actual Build button as sender.</summary>
    public event EventHandler<RoutedEventArgs>? BuildRequested;

    /// <summary>Whether Build accepts input.</summary>
    public bool CanBuild
    {
        get => GetValue(CanBuildProperty);
        set => SetValue(CanBuildProperty, value);
    }

    /// <summary>Accessible explanation of the Build state.</summary>
    public string? ReadinessStatus
    {
        get => GetValue(ReadinessStatusProperty);
        set => SetValue(ReadinessStatusProperty, value);
    }

    /// <summary>Output verification notice shown above Build.</summary>
    public string? Notice
    {
        get => GetValue(NoticeProperty);
        set => SetValue(NoticeProperty, value);
    }

    /// <summary>Whether the notice applies to the selected experience.</summary>
    public bool IsNoticeVisible
    {
        get => GetValue(IsNoticeVisibleProperty);
        set => SetValue(IsNoticeVisibleProperty, value);
    }

    /// <summary>Whether the blocker badge is shown.</summary>
    public bool HasBlocker
    {
        get => GetValue(HasBlockerProperty);
        set => SetValue(HasBlockerProperty, value);
    }

    /// <summary>Accessible text of the blocker badge.</summary>
    public string? BlockerText
    {
        get => GetValue(BlockerTextProperty);
        set => SetValue(BlockerTextProperty, value);
    }

    /// <summary>Details shown by the blocker badge tooltip.</summary>
    public object? BlockerCard
    {
        get => GetValue(BlockerCardProperty);
        set => SetValue(BlockerCardProperty, value);
    }

    /// <summary>The blocker badge, which the host may focus or route.</summary>
    internal Border Blocker => BuildBlockerTarget;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        // The card lives in a popup, outside the reach of an element-name binding.
        if (change.Property == BlockerCardProperty && BlockerDetails is not null)
        {
            BlockerDetails.DataContext = change.NewValue;
        }
    }

    private void BuildButton_OnClick(object? sender, RoutedEventArgs e)
    {
        BuildRequested?.Invoke(sender, e);
    }
}
