// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Path = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>One in-place disclosure; its body visibility is the UI-thread-only expansion state.</summary>
internal sealed class OutputLayoutDisclosure
{
    private readonly Path _chevron = OutputLayoutVisuals.Chevron();

    internal OutputLayoutDisclosure(Control label, Control body, string name, string id, bool expanded = false)
    {
        Body = body;
        Header = new OutputLayoutDisclosureButton(() => IsExpanded, SetExpanded)
        {
            Classes = { "hexChangedBlockRow" },
            Command = new RelayCommand(() => SetExpanded(!IsExpanded)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        Grid header = OutputLayoutVisuals.Grid("*,16");
        header.Children.Add(label);
        Grid.SetColumn(_chevron, 1);
        header.Children.Add(_chevron);
        Header.Content = header;
        OutputLayoutVisuals.Name(Header, name, id);
        Root = OutputLayoutVisuals.Stack("NfcSpace4");
        Root.Children.Add(Header);
        Root.Children.Add(Body);
        SetExpanded(expanded);
    }

    internal StackPanel Root { get; }
    internal OutputLayoutDisclosureButton Header { get; }
    internal Control Body { get; }
    internal bool IsExpanded => Body.IsVisible;
    internal void SetExpanded(bool value)
    {
        bool wasExpanded = IsExpanded;
        Body.IsVisible = value;
        _chevron.Data = Geometry.Parse(value ? "M 3,6 L 8,11 L 13,6" : "M 6,3 L 11,8 L 6,13");
        if (wasExpanded != value) { Header.NotifyExpansion(value); }
    }
}
