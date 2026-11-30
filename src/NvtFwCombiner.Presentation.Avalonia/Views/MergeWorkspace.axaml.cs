// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Owns the Merge layout and forwards the original Build focus target to the shell.</summary>
public sealed partial class MergeWorkspace : UserControl
{
    /// <summary>Creates the shared workspace for all Merge experiences.</summary>
    public MergeWorkspace()
    {
        InitializeComponent();
        LayoutUpdated += (_, _) =>
        {
            SyncLayoutMode();
            SyncIssueTooltips();
            SyncIssueLocation();
        };
        AddHandler(Button.ClickEvent, IssueButtonClicked);
        AddHandler(PointerPressedEvent, IssuePointerPressed);
        AddHandler(KeyDownEvent, IssueKeyDown);
        AddHandler(GotFocusEvent, (_, _) => SyncIssueTooltips());
        InitializeNarrowLayout();
        InitializeMappingIssueReveal();
    }

    /// <summary>Hides a naming template; only a name with every token resolved is shown.</summary>
    public static IValueConverter IsResolvedFileName { get; } = new FuncValueConverter<string?, bool>(
        static name => !string.IsNullOrEmpty(name) && !name.Contains('{'));

    /// <summary>Requests the shell's guarded Build entry with the actual button as sender.</summary>
    public event EventHandler<RoutedEventArgs>? BuildRequested;

    private void BuildButton_OnClick(object? sender, RoutedEventArgs e)
    {
        BuildRequested?.Invoke(sender, e);
    }
}
