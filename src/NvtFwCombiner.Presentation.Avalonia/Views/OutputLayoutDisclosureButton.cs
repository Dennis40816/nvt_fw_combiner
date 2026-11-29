// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Preserves the header's Button presentation while exposing its disclosure state.</summary>
internal sealed class OutputLayoutDisclosureButton : Button
{
    private readonly OutputLayoutDisclosure _disclosure;

    internal OutputLayoutDisclosureButton(OutputLayoutDisclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);
        _disclosure = disclosure;
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new DisclosureAutomationPeer(this);
    }

    private sealed class DisclosureAutomationPeer : ButtonAutomationPeer, IExpandCollapseProvider
    {
        private readonly OutputLayoutDisclosure _disclosure;

        internal DisclosureAutomationPeer(OutputLayoutDisclosureButton owner)
            : base(owner ?? throw new ArgumentNullException(nameof(owner)))
        {
            _disclosure = owner._disclosure;
        }

        public ExpandCollapseState ExpandCollapseState =>
            _disclosure.IsExpanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public bool ShowsMenu => false;

        public void Expand()
        {
            _disclosure.SetExpanded(true);
        }

        public void Collapse()
        {
            _disclosure.SetExpanded(false);
        }
    }
}
