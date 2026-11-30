// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Keeps the shared Button presentation while exposing whether the issue list is open.</summary>
public sealed class MergeIssueToggleButton : ToggleButton
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Button);
}
