// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Preserves the header's Button presentation while exposing its disclosure state.</summary>
internal sealed class OutputLayoutDisclosureButton(Func<bool> expanded, Action<bool> setExpanded) : Button
{
    private bool IsExpanded => expanded();

    internal void NotifyExpansion(bool value)
    {
        ControlAutomationPeer.FromElement(this)?.RaisePropertyChangedEvent(
            ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
            value ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded,
            value ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);
    }

    private void SetExpanded(bool value)
    {
        if (value != IsExpanded) { setExpanded(value); }
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new DisclosureAutomationPeer(this);
    }

    private sealed class DisclosureAutomationPeer(OutputLayoutDisclosureButton owner) : ButtonAutomationPeer(owner), IExpandCollapseProvider
    {
        public ExpandCollapseState ExpandCollapseState =>
            owner.IsExpanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public bool ShowsMenu => false;

        public void Expand()
        {
            owner.SetExpanded(true);
        }

        public void Collapse()
        {
            owner.SetExpanded(false);
        }
    }
}
