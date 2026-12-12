// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>All output-layout disclosures expose their live state and changes to assistive technology.</summary>
public sealed class OutputLayoutDisclosureAutomationTests
{
    /// <summary>Providers, pointer activation, keyboard activation and commands share one observable state.</summary>
    [AvaloniaFact]
    public void TechnicalDisclosureReportsEveryTransition()
    {
        using OutputLayoutPanelTestHost host = new();
        host.Click(host.Lines[0]);
        Button header = host.Technical;
        AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(header);
        IExpandCollapseProvider provider = Assert.IsType<IExpandCollapseProvider>(peer.GetProvider<IExpandCollapseProvider>(), exactMatch: false);
        Assert.NotNull(peer.GetProvider<IInvokeProvider>());
        Assert.False(provider.ShowsMenu);
        Assert.Equal(AutomationProperties.GetAutomationId(header), peer.GetAutomationId());
        Assert.Equal(AutomationProperties.GetName(header), peer.GetName());
        Assert.Equal(typeof(Button), header.StyleKey);
        Assert.Contains("hexChangedBlockRow", header.Classes);
        Assert.True(peer.IsKeyboardFocusable());
        var changes = new List<AutomationPropertyChangedEventArgs>();
        peer.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty) { changes.Add(args); }
        };

        AssertState(header, provider, false);
        provider.Collapse();
        Assert.Empty(changes);
        provider.Expand();
        AssertTransition(header, provider, changes, expanded: true);
        provider.Expand();
        Assert.Empty(changes);
        provider.Collapse();
        AssertTransition(header, provider, changes, expanded: false);
        host.Layout();

        host.Click(header);
        AssertTransition(header, provider, changes, expanded: true);
        host.Click(header);
        AssertTransition(header, provider, changes, expanded: false);

        Assert.True(header.Focus(NavigationMethod.Tab));
        host.Key(Key.Enter, PhysicalKey.Enter);
        AssertTransition(header, provider, changes, expanded: true);
        Assert.True(header.IsFocused);
        host.Key(Key.Space, PhysicalKey.Space, " ");
        AssertTransition(header, provider, changes, expanded: false);
        Assert.True(header.IsFocused);

        header.Command!.Execute(null);
        AssertTransition(header, provider, changes, expanded: true);
        header.Command.Execute(null);
        AssertTransition(header, provider, changes, expanded: false);
    }

    /// <summary>A peer created after a code-driven change reads current state and observes later changes.</summary>
    [AvaloniaFact]
    public void LatePeerReadsProgrammaticStateAndReceivesOnlyActualChanges()
    {
        var disclosure = new OutputLayoutDisclosure(new TextBlock(), new StackPanel(), "Details", "OutputLayout.Test");
        disclosure.SetExpanded(true);
        AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(disclosure.Header);
        IExpandCollapseProvider provider = Assert.IsType<IExpandCollapseProvider>(peer.GetProvider<IExpandCollapseProvider>(), exactMatch: false);
        AssertState(disclosure.Header, provider, expanded: true);
        var changes = new List<AutomationPropertyChangedEventArgs>();
        peer.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty) { changes.Add(args); }
        };

        disclosure.SetExpanded(true);
        Assert.Empty(changes);
        disclosure.SetExpanded(false);
        AssertTransition(disclosure.Header, provider, changes, expanded: false);
        disclosure.SetExpanded(false);
        Assert.Empty(changes);
        disclosure.SetExpanded(true);
        AssertTransition(disclosure.Header, provider, changes, expanded: true);
    }

    /// <summary>Only the entry owning the inline reports Expanded, including switches without a collapse frame.</summary>
    [AvaloniaFact]
    public void OnlyActiveLineExposesExpandedStateAndNotifiesOnSwitch()
    {
        using OutputLayoutPanelTestHost host = new();
        AutomationPeer first = ControlAutomationPeer.CreatePeerForElement(host.Lines[0]);
        IExpandCollapseProvider a = first.GetProvider<IExpandCollapseProvider>()!;
        IExpandCollapseProvider b = ControlAutomationPeer.CreatePeerForElement(host.Lines[1]).GetProvider<IExpandCollapseProvider>()!;
        Assert.NotNull(first.GetProvider<IInvokeProvider>());
        var changes = new List<AutomationPropertyChangedEventArgs>();
        first.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty) { changes.Add(args); }
        };
        a.Expand();
        a.Expand();
        Assert.Equal(ExpandCollapseState.Expanded, a.ExpandCollapseState);
        Assert.Equal(ExpandCollapseState.Collapsed, b.ExpandCollapseState);
        b.Expand();
        Assert.Equal(ExpandCollapseState.Collapsed, a.ExpandCollapseState);
        Assert.Equal(ExpandCollapseState.Expanded, b.ExpandCollapseState);
        a.Collapse();
        Assert.True(host.Inline.IsVisible);
        Assert.Equal([ExpandCollapseState.Expanded, ExpandCollapseState.Collapsed], changes.Select(static change => (ExpandCollapseState)change.NewValue!));
        b.Collapse();
        Assert.False(host.Inline.IsVisible);
    }

    private static void AssertState(Button header, IExpandCollapseProvider provider, bool expanded)
    {
        Assert.Equal(expanded, OutputLayoutPanelTestHost.Body(header).IsVisible);
        Assert.Equal(expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed, provider.ExpandCollapseState);
    }

    private static void AssertTransition(Button header, IExpandCollapseProvider provider,
        List<AutomationPropertyChangedEventArgs> changes, bool expanded)
    {
        AssertState(header, provider, expanded);
        AutomationPropertyChangedEventArgs change = Assert.Single(changes);
        Assert.Equal(expanded ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded, change.OldValue);
        Assert.Equal(expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed, change.NewValue);
        changes.Clear();
    }
}
