using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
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

/// <summary>Actual dialog bindings, controls, optional session lifecycle and localized vendor authoring.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class VendorOptionsDialogTests
{
    /// <summary>The upward Vendor popup preserves both control edges without changing downward shared popups.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task UpwardVendorPopupAlignsWithBothControlEdges(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            width: 1280, height: 900, dark: dark, chinese: chinese, vendorOptionsSession: Create());
        await host.LoadStandardAsync();
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        ComboBox combo = VendorCombo(host);
        combo.IsDropDownOpen = true;
        host.Render();
        Popup popup = Assert.Single(combo.GetVisualDescendants().OfType<Popup>());
        Border surface = Assert.IsType<Border>(popup.Child);
        Assert.Equal(host.Bounds(combo).Left, host.Bounds(surface).Left, 1);
        Assert.Equal(host.Bounds(combo).Right, host.Bounds(surface).Right, 1);
        Assert.True(host.Bounds(surface).Bottom < host.Bounds(combo).Top);
        combo.IsDropDownOpen = false;
    }

    /// <summary>An empty injected port hides the section; production and declared ports start at None with no capability rows.</summary>
    /// <remarks>An absent injected session now uses the production proposal; an explicitly empty session remains hidden.</remarks>
    [AvaloniaTheory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("declared")]
    public async Task OptionalSectionAndDefaultStateFollowOnlyThePort(string context)
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession? session = context == "missing" ? null : Create(context == "empty" ? [] : Vendors);
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        VendorOptionsSection section = Section(host);
        Assert.Equal(context != "empty", section.IsEffectivelyVisible);
        Assert.Empty(Vm(host).VendorOptions.Settings);
        Assert.Equal(Vm(host).Text.OutputDeliveryReadySummary, Status(host).Text);
        Assert.False(Icon(host).IsEffectivelyVisible);
        Assert.True(Confirm(host).IsEnabled);
        if (context == "declared")
        {
            Assert.Equal("None", Assert.IsType<VendorListEntry>(VendorCombo(host).SelectedItem).Label);
            Assert.Null(session!.SelectedVendor);
            Assert.True(session.HasSubscribers);
            Assert.Empty(VendorControls<ToggleSwitch>(host));
            Assert.Empty(VendorControls<ComboBox>(host));
        }
    }

    /// <summary>Group captions cannot be selected, empty groups disappear and data order is preserved within a group.</summary>
    /// <remarks>Without the change the grouped vendor control, disabled caption containers and upward popup do not exist.</remarks>
    [AvaloniaFact]
    public async Task GroupedDropdownSkipsCaptionsAndOpensUpwards()
    {
        using var workspace = TempWorkspace.CreateShort();
        VendorChoice second = new("second-panel", VendorKind.PanelMaker, "Second panel");
        FakeVendorOptionsSession session = Create([second, Vendors[0], Vendors[2]]);
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        ComboBox combo = VendorCombo(host);
        combo.IsDropDownOpen = true;
        host.Render();
        string[] expected = ["None", "Panel maker", "Second panel", "INX", "OEM", "Example vendor B"];
        Assert.Equal(expected, combo.Items.Cast<VendorListEntry>().Select(static item => item.Label));
        Assert.Equal(PlacementMode.TopEdgeAlignedLeft, combo.GetVisualDescendants().OfType<Popup>().Single().Placement);
        for (int index = 0; index < combo.ItemCount; index++)
        {
            var entry = (VendorListEntry)combo.Items[index]!;
            ComboBoxItem container = Assert.IsType<ComboBoxItem>(combo.ContainerFromIndex(index));
            Assert.Equal(entry.CanSelect, container.IsEnabled);
            if (!entry.CanSelect)
            {
                Vm(host).VendorOptions.SelectedVendor = entry;
                Assert.Null(session.SelectedVendor);
            }
        }
        Assert.True(combo.Focus(NavigationMethod.Tab));
        combo.IsDropDownOpen = false;
        Press(host, Key.Down, PhysicalKey.ArrowDown);
        Assert.Equal(second, session.SelectedVendor);
        Assert.Equal("Second panel", Assert.IsType<VendorListEntry>(combo.SelectedItem).Label);
    }

    /// <summary>Switches and methods appear in port order, write immediately and disappear again at None.</summary>
    /// <remarks>Without the change no setting writes or vendor tab stops exist and the size row ignores OutputLength.</remarks>
    [AvaloniaFact]
    public async Task FooterRowsSizeAndKeyboardFollowPublishedState()
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        string originalSize = Vm(host).FlashOutputSize;
        Select(host, Vendors[0]);
        ToggleSwitch toggle = VendorControls<ToggleSwitch>(host).Single();
        Assert.False(toggle.IsChecked);
        Assert.Empty(VendorControls<ComboBox>(host));
        Assert.Equal("Append footer", AutomationProperties.GetName(toggle));
        Assert.Equal("checksum32", Method(session).Value);
        Assert.True(VendorCombo(host).Focus(NavigationMethod.Tab));
        Press(host, Key.Tab, PhysicalKey.Tab);
        Assert.Same(toggle, host.Window.FocusManager?.GetFocusedElement());
        toggle.IsChecked = true;
        host.Render();
        Assert.True(Enabled(session));
        ComboBox method = VendorControls<ComboBox>(host).Single();
        Assert.Equal("checksum32", Assert.IsType<VendorOptionChoice>(method.SelectedItem).Label);
        Assert.Equal("Footer method", AutomationProperties.GetName(method));
        Assert.Equal(Methods, method.Items.Cast<VendorOptionChoice>());
        Press(host, Key.Tab, PhysicalKey.Tab);
        Assert.Same(method, host.Window.FocusManager?.GetFocusedElement());
        Press(host, Key.Tab, PhysicalKey.Tab);
        Assert.Equal("CancelButton", Assert.IsType<Button>(host.Window.FocusManager?.GetFocusedElement()).Name);
        Press(host, Key.Tab, PhysicalKey.Tab);
        Assert.Same(Confirm(host), host.Window.FocusManager?.GetFocusedElement());
        Assert.Equal(originalSize, Vm(host).FlashOutputSize);
        session.SetOutputState(262144);
        host.Render();
        Assert.Equal(originalSize, Vm(host).FlashOutputSize);
        session.SetOutputState(262160);
        host.Render();
        Assert.Equal(Size(16, 262160), Vm(host).FlashOutputSize);
        session.SetOutputState(262168);
        host.Render();
        Assert.Equal(Size(24, 262168), Vm(host).FlashOutputSize);
        Assert.Contains(Modal(host).GetVisualDescendants().OfType<TextBlock>(), block => block.Text == Size(24, 262168));
        session.SetOutputState(null);
        host.Render();
        Assert.Equal(originalSize, Vm(host).FlashOutputSize);
        toggle.IsChecked = false;
        host.Render();
        Assert.False(Enabled(session));
        Assert.Empty(VendorControls<ComboBox>(host));
        Select(host, null);
        Assert.Empty(VendorControls<ToggleSwitch>(host));
        Assert.Empty(Vm(host).VendorOptions.Settings);
        Assert.Equal(originalSize, Vm(host).FlashOutputSize);
    }

    /// <summary>Unverified and Problem warnings share one line/icon, while blocking validation keeps priority and Continue policy.</summary>
    /// <remarks>Without the change the status line ignores unverified choices and Problem; validation and button assertions preserve existing policy.</remarks>
    [AvaloniaFact]
    public async Task WarningPriorityAndContinueStyleRemainIndependentOfVendorWarnings()
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
        host.Render();
        ComboBox method = VendorControls<ComboBox>(host).Single();
        Assert.Equal("checksum32", Assert.IsType<VendorOptionChoice>(method.SelectedItem).Value);
        Assert.Empty(Vm(host).VendorOptions.Warning);
        method.SelectedItem = Methods[^1];
        host.Render();
        Assert.Equal(Methods[^1].Value, Method(session).Value);
        Assert.Equal(Vm(host).Text.Format("VendorUnverified", "crc32"), Status(host).Text);
        Assert.Contains("warningText", Status(host).Classes);
        Assert.True(Icon(host).IsEffectivelyVisible);
        Assert.True(Confirm(host).IsEnabled);
        Assert.Contains("primary", Confirm(host).Classes);
        session.SetOutputState(null, new UiPortMessage("vendor-options.future-reason", []));
        host.Render();
        Assert.Equal($"Vendor options were not applied.\n{Vendors[0].DisplayName}\nReopen Build settings.", Status(host).Text?.ReplaceLineEndings("\n"));
        Assert.Equal("vendor-options.future-reason", ToolTip.GetTip(Status(host)));
        session.SetOutputState(null, new UiPortMessage("vendor-options.unavailable", []));
        host.Render();
        Assert.Equal(Vm(host).Text.Get("VendorUnavailable"), Status(host).Text);
        Assert.True(Icon(host).IsEffectivelyVisible);
        Assert.True(Confirm(host).IsEnabled);
        Vm(host).BeginOutputFileNameEdit();
        Vm(host).SetOutputFileName("bad/name.bin");
        host.Render();
        Assert.True(Vm(host).HasValidationMessage);
        Assert.False(Confirm(host).IsEnabled);
        Assert.False(Status(host).IsEffectivelyVisible);
        Assert.False(Icon(host).IsEffectivelyVisible);
        Assert.Contains(Modal(host).GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && block.Text == Vm(host).ValidationMessage);
        Vm(host).CompleteOutputFileNameEdit();
        session.SetOutputState(null);
        Select(host, null);
        host.Render();
        Assert.False(Icon(host).IsEffectivelyVisible);
        Assert.Equal(Vm(host).Text.OutputDeliveryReadySummary, Status(host).Text);
    }

    /// <summary>Capability availability and per-setting permission disable controls and translate the exact typed reason.</summary>
    /// <remarks>Without the change no capability/setting permissions or typed reason tooltips reach these controls.</remarks>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledSettingsExposeLocalizedPortReasons(bool capabilityAvailable)
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create(capabilities: [Footer(available: capabilityAvailable, canChange: false)]);
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        ToggleSwitch toggle = VendorControls<ToggleSwitch>(host).Single();
        Assert.False(toggle.IsEnabled);
        Assert.Equal(capabilityAvailable ? Vm(host).Text.Get("VendorReadOnly") : Vm(host).Text.Get("VendorUnavailable"), ToolTip.GetTip(toggle));
        Assert.True(ToolTip.GetShowOnDisabled(toggle));
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal("附加 footer", AutomationProperties.GetName(toggle));
        Assert.Equal(capabilityAvailable ? Vm(host).Text.Get("VendorReadOnly") : Vm(host).Text.Get("VendorUnavailable"), ToolTip.GetTip(toggle));
        Assert.False(Enabled(session));
        VendorCapability capability = session.Capabilities[0];
        session.SetCapabilities(Vendors[0].Id, [capability with { Settings = [.. capability.Settings.Select(setting =>
            setting is VendorToggleSetting toggleSetting ? toggleSetting with { Value = true } : setting)] }]);
        host.Render();
        ComboBox disabledMethod = VendorControls<ComboBox>(host).Single();
        Assert.False(disabledMethod.IsEnabled);
        Assert.Equal(capabilityAvailable ? Vm(host).Text.Get("VendorReadOnly") : Vm(host).Text.Get("VendorUnavailable"), ToolTip.GetTip(disabledMethod));
    }

    /// <summary>External Changed publications refresh permission, row order, complete length and all localized labels.</summary>
    /// <remarks>Without the change no vendor Changed subscriber or bilingual vendor projection refreshes the dialog.</remarks>
    [AvaloniaFact]
    public async Task ChangedAndLanguageSwitchRetranslateWithoutRewritingSettings()
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetOutputState(262160);
        host.Render();
        int writes = 0;
        session.Changed += (_, _) => writes++;
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal("廠商", AutomationProperties.GetName(VendorCombo(host)));
        Assert.Equal(["無", "面板廠", "INX", "Tier 1", "Example vendor A", "車廠", "Example vendor B"],
            VendorCombo(host).Items.Cast<VendorListEntry>().Select(static entry => entry.Label));
        Assert.Equal("附加 footer", AutomationProperties.GetName(VendorControls<ToggleSwitch>(host).Single()));
        Assert.Equal("Footer 方法", AutomationProperties.GetName(VendorControls<ComboBox>(host).Single()));
        Assert.Equal(Vm(host).Text.Format("VendorUnverified", "crc32"), Status(host).Text);
        Assert.Equal(0, writes);
        host.Shell.SelectedLanguage = "English";
        host.Render();
        Assert.Equal("Vendor", AutomationProperties.GetName(VendorCombo(host)));
        Assert.Equal("Append footer", AutomationProperties.GetName(VendorControls<ToggleSwitch>(host).Single()));
        Assert.Equal("Footer method", AutomationProperties.GetName(VendorControls<ComboBox>(host).Single()));
        Assert.Equal(Vm(host).Text.Format("VendorUnverified", "crc32"), Status(host).Text);
        Assert.Equal(0, writes);
        VendorCapability footer = session.Capabilities[0];
        VendorCapability second = footer with { Id = "second-footer", TitleKey = "Second capability" };
        session.SetCapabilities(Vendors[0].Id, [second, footer]);
        host.Render();
        Assert.Equal([VendorFooterOptionIds.Enabled, VendorFooterOptionIds.Method, VendorFooterOptionIds.Enabled, VendorFooterOptionIds.Method], Vm(host).VendorOptions.Settings.Select(static row => row.Id));
        Assert.Equal(["Second capability", "Footer method", "Append footer", "Footer method"],
            Vm(host).VendorOptions.Settings.Select(static row => row.Label));
        session.SetContext([], new Dictionary<string, IReadOnlyList<VendorCapability>>());
        host.Render();
        Assert.False(Section(host).IsEffectivelyVisible);
        Assert.Empty(Vm(host).VendorOptions.Settings);
    }

    /// <summary>A silent repeated method-required refusal still returns the switch to its accepted off state.</summary>
    /// <remarks>Without readback notification a two-way switch can retain a rejected value when the port emits no second Changed.</remarks>
    [AvaloniaFact]
    public async Task RepeatedRefusalCannotLeaveTheSwitchVisuallyEnabled()
    {
        using var workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create(capabilities: [Footer(choices: [])]);
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        ToggleSwitch toggle = VendorControls<ToggleSwitch>(host).Single();
        int changes = 0;
        session.Changed += (_, _) => changes++;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            toggle.IsChecked = true;
            host.Render();
            Assert.False(toggle.IsChecked);
            Assert.False(Enabled(session));
            Assert.Equal(Vm(host).Text.Get("VendorMethodRequired"), Status(host).Text);
            Assert.Empty(VendorControls<ComboBox>(host));
        }
        Assert.Equal(1, changes);
    }

    /// <summary>A method refused because it turned read-only mid-selection returns to the accepted choice.</summary>
    /// <remarks>Without a readback the list keeps the refused pick when the port republishes the same choice list,
    /// because the binding sees no new value to write.</remarks>
    [AvaloniaFact]
    public async Task RefusedMethodReturnsToTheAcceptedChoice()
    {
        using var workspace = TempWorkspace.CreateShort();
        ImmutableList<VendorOptionChoice> reused = [.. Methods];
        FakeVendorOptionsSession session = Create(capabilities: [Footer(choices: reused)]);
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Select(host, Vendors[0]);
        VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
        host.Render();
        ComboBox method = VendorControls<ComboBox>(host).Single();
        string? accepted = Method(session).Value;
        VendorCapability capability = session.Capabilities.Single();
        // Published off the UI thread, so the dialog still offers the list when the user picks.
        var publisher = new Thread(() => session.SetCapabilities(Vendors[0].Id, [capability with { Settings =
            [.. capability.Settings.Select(static setting =>
                setting is VendorChoiceSetting choice ? choice with { CanChange = false } : setting)] }]));
        publisher.Start();
        publisher.Join();
        Assert.True(method.IsEnabled);

        // The path a user pick takes: the control changes its own current value.
        method.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, Methods[^1]);
        host.Render();

        Assert.Same(reused, Method(session).Choices);
        Assert.Equal("vendor-options.read-only", session.Problem?.Code);
        Assert.Equal(accepted, Method(session).Value);
        Assert.Equal(accepted, Assert.IsType<VendorOptionChoice>(method.SelectedItem).Value);
        Assert.False(method.IsEnabled);
    }

    /// <summary>The A FlashCode row follows footer changes and shows the length of the finished file.</summary>
    [AvaloniaFact]
    public async Task AdditionalFlashCodeSizeTracksTheFooter()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync();
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleEnabled(true);
        vm.SetBundleFolderName("delivery");
        vm.SetAdditionalDeliveryEnabled(true);
        host.Render();
        Assert.True(vm.AdditionalDeliveryEnabled);
        string plain = string.Format(CultureInfo.CurrentCulture, "256 KiB ({0:N0} bytes)", 262144);
        Assert.Equal(plain, vm.AdditionalOutputSize);
        VendorCombo(host).SelectedItem = vm.VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
        host.Render();
        ToggleSwitch toggle = Assert.Single(VendorControls<ToggleSwitch>(host));
        toggle.IsChecked = true;
        host.Render();
        string finished = string.Format(CultureInfo.CurrentCulture, "256 KiB + 16 B ({0:N0} bytes)", 262160);
        Assert.Equal(finished, vm.AdditionalOutputSize);
        TextBlock size = Assert.Single(Modal(host).GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == finished);
        toggle.IsChecked = false;
        host.Render();
        Assert.Equal(plain, size.Text);
        toggle.IsChecked = true;
        host.Render();
        Assert.Equal(finished, size.Text);
        string path = Path.Combine(workspace.Root, "delivery", vm.DeliveryAdditionalOutputFileName);
        await vm.ConfirmBundleAsync();

        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.Equal(262160L, new FileInfo(path).Length);
    }

    private static async Task<MergeOutputLayoutTestHost> OpenAsync(TempWorkspace workspace, FakeVendorOptionsSession? session)
    {
        MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, vendorOptionsSession: session);
        try
        {
            host.Window.WindowState = WindowState.Normal;
            await host.LoadStandardAsync();
            await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
            host.Render();
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    private static void Select(MergeOutputLayoutTestHost host, VendorChoice? vendor)
    {
        ComboBox combo = VendorCombo(host);
        combo.SelectedItem = combo.Items.Cast<VendorListEntry>().Single(entry => entry.CanSelect && entry.Vendor == vendor);
        host.Render();
    }

    private static OutputDeliveryConfirmationViewModel Vm(MergeOutputLayoutTestHost host)
    {
        return host.Shell.OutputDelivery;
    }

    private static OutputDeliveryConfirmationModal Modal(MergeOutputLayoutTestHost host)
    {
        return host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>().Single();
    }

    private static VendorOptionsSection Section(MergeOutputLayoutTestHost host)
    {
        return Modal(host).FindControl<VendorOptionsSection>("VendorSection")!;
    }

    private static ComboBox VendorCombo(MergeOutputLayoutTestHost host)
    {
        return Section(host).FindControl<ComboBox>("VendorChoice")!;
    }

    private static TextBlock Status(MergeOutputLayoutTestHost host)
    {
        return Modal(host).FindControl<TextBlock>("BuildReadinessSummary")!;
    }

    private static Avalonia.Controls.Shapes.Path Icon(MergeOutputLayoutTestHost host)
    {
        return Modal(host).FindControl<Avalonia.Controls.Shapes.Path>("VendorWarningIcon")!;
    }

    private static Button Confirm(MergeOutputLayoutTestHost host)
    {
        return Modal(host).FindControl<Button>("ConfirmButton")!;
    }

    private static IEnumerable<T> VendorControls<T>(MergeOutputLayoutTestHost host) where T : Control
    {
        return Section(host).FindControl<ItemsControl>("VendorSettings")!.GetVisualDescendants().OfType<T>()
            .Where(static control => control.IsEffectivelyVisible);
    }

    private static VendorChoiceSetting Method(FakeVendorOptionsSession session)
    {
        return session.Capabilities.Single().Settings.OfType<VendorChoiceSetting>().Single();
    }

    private static bool Enabled(FakeVendorOptionsSession session)
    {
        return session.Capabilities.Single().Settings.OfType<VendorToggleSetting>().Single().Value;
    }

    private static string Size(int difference, int length)
    {
        return string.Format(CultureInfo.CurrentCulture, "256 KiB + {0:N0} B ({1:N0} bytes)", difference, length);
    }

    /// <summary>Presses and releases the supplied key before rendering the host.</summary>
    internal static void Press(MergeOutputLayoutTestHost host, Key key, PhysicalKey physicalKey)
    {
        host.Window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        host.Window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        host.Render();
    }
}
