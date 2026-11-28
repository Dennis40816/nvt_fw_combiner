// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>All output-layout disclosures expose their live state and changes to assistive technology.</summary>
public sealed class OutputLayoutDisclosureAutomationTests
{
    /// <summary>Providers, pointer activation, keyboard activation and commands share one observable state.</summary>
    [AvaloniaTheory]
    [InlineData("group")]
    [InlineData("row")]
    [InlineData("technical")]
    [InlineData("pin-cluster")]
    public void EveryDisclosureReportsStateAndNotifiesOnEachTransition(string kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        using OutputLayoutPanelTestHost host = CreateHost(kind);
        Button header = FindHeader(host, kind);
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

        bool initiallyExpanded = kind is "group" or "pin-cluster";
        AssertState(header, provider, initiallyExpanded);
        provider.Collapse();
        if (initiallyExpanded) { AssertTransition(header, provider, changes, expanded: false); }
        else { Assert.Empty(changes); }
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

    private static OutputLayoutPanelTestHost CreateHost(string kind)
    {
        return kind == "pin-cluster"
            ? new OutputLayoutPanelTestHost(new(Enumerable.Range(0, 20).Select(index =>
                OutputLayoutPanelTestHost.Slice(index * 50, (index + 1) * 50, $"Block {index}", slot: $"slot{index}"))), width: 420)
            : new OutputLayoutPanelTestHost();
    }

    private static Button FindHeader(OutputLayoutPanelTestHost host, string kind)
    {
        switch (kind)
        {
            case "group":
                return host.Group(OutputLayoutGroupKind.Write);
            case "row":
                return host.Row("1");
            case "technical":
                host.Click(host.Row("1"));
                return host.Technical("1");
            case "pin-cluster":
                Border pin = Assert.IsType<Border>(host.Pins.Children.First(control =>
                    ((OutputLayoutPanelRow[])control.DataContext!).Length > 1));
                OutputLayoutPanelRow[] rows = (OutputLayoutPanelRow[])pin.DataContext!;
                host.Click(pin);
                return host.Find<Button>($"OutputLayout.PinCluster.{rows[0].FirstPin}–{rows[^1].LastPin}");
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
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
