// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Owns the Merge layout and issue navigation.</summary>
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
        DetachedFromVisualTree += (_, _) => ReleaseBuildTarget();
        InitializeNarrowLayout();
    }
}
