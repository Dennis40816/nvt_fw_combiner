using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VendorOptionsDialogTests
{
    /// <summary>All cancel routes restore both visited vendors and all values; Continue keeps the live selection and unsubscribes.</summary>
    /// <remarks>Without the change the dialog neither snapshots/restores vendor values nor removes a vendor subscription on close.</remarks>
    [AvaloniaTheory]
    [InlineData("cancel", false)]
    [InlineData("escape", false)]
    [InlineData("close", false)]
    [InlineData("continue", false)]
    [InlineData("cancel", true)]
    [InlineData("escape", true)]
    [InlineData("close", true)]
    [InlineData("continue", true)]
    public async Task ClosingRestoresOpeningValuesUnlessContinueAcceptsThem(string route, bool initiallySelected)
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        if (initiallySelected)
        {
            session.SelectedVendor = Vendors[0];
            session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
            session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        }
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "checksum32");
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, false);
        Select(host, Vendors[1]);
        VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
        host.Render();
        VendorControls<ComboBox>(host).Single().SelectedItem = Methods[^1];
        host.Render();
        Assert.True(session.HasSubscribers);
        if (route == "escape")
        {
            _ = VendorCombo(host).Focus(NavigationMethod.Tab);
            Press(host, Key.Escape, PhysicalKey.Escape);
        }
        else if (route == "continue")
        {
            Assert.True(Confirm(host).IsEnabled);
            await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(Vm(host),
                () => Task.FromResult<string?>(workspace.PathFor("vendor-output.bin")),
                () => Task.FromResult<string?>(null));
        }
        else
        {
            string button = route == "close" ? "CloseButton" : "CancelButton";
            Assert.True(Modal(host).FindControl<Button>(button)!.Focus(NavigationMethod.Tab));
            Press(host, Key.Space, PhysicalKey.Space);
        }
        host.Render();
        Assert.False(Vm(host).IsOpen);
        Assert.False(session.HasSubscribers);
        VendorChoice? expected = route == "continue" ? Vendors[1] : initiallySelected ? Vendors[0] : null;
        Assert.Equal(expected, session.SelectedVendor);
        session.SelectedVendor = Vendors[0];
        Assert.Equal(initiallySelected && route != "continue", Enabled(session));
        Assert.Equal(initiallySelected && route != "continue" ? Methods[^1].Value : "checksum32", Method(session).Value);
        session.SelectedVendor = Vendors[1];
        Assert.Equal(route == "continue", Enabled(session));
        Assert.Equal(route == "continue" ? Methods[^1].Value : "checksum32", Method(session).Value);
        session.SelectedVendor = expected;
        string closedStatus = Vm(host).BuildReadinessSummary;
        session.SetOutputState(262168, new UiPortMessage("vendor-options.unavailable", []));
        Assert.Equal(closedStatus, Vm(host).BuildReadinessSummary);
        if (route != "continue")
        {
            await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
            host.Render();
            Assert.True(session.HasSubscribers);
            Assert.Equal(expected, session.SelectedVendor);
            Vm(host).CancelCommand.Execute(null);
            Assert.False(session.HasSubscribers);
        }
    }

    /// <summary>Removing the dialog from the visual tree also rolls back and releases the optional session.</summary>
    /// <remarks>Without the change there is no dialog-owned rollback or vendor subscription cleanup on visual detach.</remarks>
    [AvaloniaFact]
    public async Task DetachedDialogRestoresAndUnsubscribes()
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
        host.Render();
        host.Window.FindControl<ContentControl>("OutputDeliveryConfirmationModalHost")!.Content = null;
        host.Render();
        Assert.False(session.HasSubscribers);
        Assert.Null(session.SelectedVendor);
        session.SelectedVendor = Vendors[0];
        Assert.False(Enabled(session));
    }

    /// <summary>Closing the retained dialog dismisses an open vendor or method popup.</summary>
    [AvaloniaTheory]
    [InlineData("vendor")]
    [InlineData("method")]
    public async Task ClosingDismissesOpenVendorAndMethodDropdowns(string dropdown)
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
        host.Render();
        ComboBox[] combos = [.. Section(host).GetVisualDescendants().OfType<ComboBox>()];
        ComboBox open = dropdown == "vendor" ? VendorCombo(host) : VendorControls<ComboBox>(host).Single();
        open.IsDropDownOpen = true;
        host.Render();
        Assert.True(open.IsDropDownOpen);
        Popup popup = Assert.Single(open.GetVisualDescendants().OfType<Popup>());
        Assert.True(popup.IsOpen);

        Vm(host).CancelCommand.Execute(null);
        host.Render();

        Assert.False(Vm(host).IsOpen);
        Assert.All(combos, static combo => Assert.False(combo.IsDropDownOpen));
        Assert.False(popup.IsOpen);
        Assert.False(session.HasSubscribers);
    }

    /// <summary>Worker notifications pending at close cannot change closed rows or duplicate rows after reopening.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueuedWorkerNotificationCannotChangeClosedOrReopenedDialog(bool reopen)
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        VendorOptionsViewModel options = Vm(host).VendorOptions;
        VendorSettingViewModel openingRow = Assert.Single(options.Settings);
        int refreshes = 0;
        options.PropertyChanged += (_, args) =>
        {
            if (string.IsNullOrEmpty(args.PropertyName)) { refreshes++; }
        };
        VendorCapability footer = session.Capabilities[0];
        VendorCapability second = footer with { Id = "second-footer", TitleKey = "Second capability" };
        var publisher = new Thread(() => session.SetCapabilities(Vendors[0].Id, [second, footer]));
        publisher.Start();
        // Join keeps the dispatcher notification queued until after Cancel below.
        Assert.True(publisher.Join(TimeSpan.FromSeconds(10)));
        Assert.Same(openingRow, Assert.Single(options.Settings));
        Assert.Equal(0, refreshes);

        Vm(host).CancelCommand.Execute(null);
        string closedStatus = Vm(host).BuildReadinessSummary;
        Assert.False(Vm(host).IsOpen);
        Assert.False(session.HasSubscribers);
        Assert.Same(openingRow, Assert.Single(options.Settings));
        Assert.False(openingRow.ToggleValue);
        Assert.Equal(0, refreshes);

        if (reopen)
        {
            await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
            host.Render();
            Assert.True(Vm(host).IsOpen);
            Assert.True(session.HasSubscribers);
            Assert.Null(session.SelectedVendor);
            Assert.Empty(options.Settings);
            Select(host, Vendors[0]);
            Assert.Equal(["Second capability", "Append footer"], options.Settings.Select(static row => row.Label));
            Assert.Equal(2, VendorControls<ToggleSwitch>(host).Count());
            Assert.Empty(VendorControls<ComboBox>(host));
            Assert.Equal(2, options.Settings.Distinct().Count());
            Vm(host).CancelCommand.Execute(null);
            host.Render();
            Assert.False(session.HasSubscribers);
        }
        else
        {
            host.Render();
            Assert.Equal(0, refreshes);
            Assert.Equal(closedStatus, Vm(host).BuildReadinessSummary);
            Assert.Same(openingRow, Assert.Single(options.Settings));
            Assert.False(openingRow.ToggleValue);
        }
    }
}
