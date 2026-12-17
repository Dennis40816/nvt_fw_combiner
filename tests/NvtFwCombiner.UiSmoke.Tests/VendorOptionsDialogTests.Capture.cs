using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VendorOptionsDialogTests
{
    /// <summary>Captures the unchanged dialog and every approved vendor state before checking it in both themes/languages.</summary>
    /// <remarks>The before frame preserves existing layout; all five vendor states require the new production section and warning bindings.</remarks>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CaptureApprovedVendorStates(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        string theme = dark ? "dark" : "light";
        string language = chinese ? "zh-TW" : "en";
        bool beforeVisible;
        bool beforeWarning;
        await using (MergeOutputLayoutTestHost before = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: dark, chinese: chinese, vendorOptionsSession: Create([])))
        {
            before.Window.WindowState = WindowState.Normal;
            await before.LoadStandardAsync();
            await before.Shell.Merge.RequestBuildOutputDeliveryAsync();
            before.Render();
            before.Capture($"vendor-before-{theme}-{language}");
            beforeVisible = Section(before).IsEffectivelyVisible;
            beforeWarning = Icon(before).IsEffectivelyVisible;
        }
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: dark, chinese: chinese, vendorOptionsSession: session);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        host.Capture($"vendor-none-{theme}-{language}");
        string? noneLabel = (VendorCombo(host).SelectedItem as VendorListEntry)?.Label;
        int noneToggleCount = VendorControls<ToggleSwitch>(host).Count();
        VendorCombo(host).IsDropDownOpen = true;
        host.Render();
        host.Capture($"vendor-open-{theme}-{language}");
        bool dropdownOpen = VendorCombo(host).IsDropDownOpen;
        PlacementMode placement = VendorCombo(host).GetVisualDescendants().OfType<Popup>().Single().Placement;
        int captions = VendorCombo(host).Items.Cast<VendorListEntry>().Count(static item => !item.CanSelect);
        VendorCombo(host).IsDropDownOpen = false;
        Select(host, Vendors[0]);
        host.Capture($"vendor-off-{theme}-{language}");
        bool? offChecked = VendorControls<ToggleSwitch>(host).Single().IsChecked;
        int offMethodCount = VendorControls<ComboBox>(host).Count();
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetOutputState(262160);
        host.Render();
        // The switch thumb slides; a frame taken at once shows it halfway.
        await Task.Delay(TimeSpan.FromMilliseconds(400), TestContext.Current.CancellationToken);
        host.Capture($"vendor-on-{theme}-{language}");
        bool? onChecked = VendorControls<ToggleSwitch>(host).Single().IsChecked;
        string? onMethod = (VendorControls<ComboBox>(host).Single().SelectedItem as VendorOptionChoice)?.Label;
        string onSize = Vm(host).FlashOutputSize;
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        host.Render();
        host.Capture($"vendor-unverified-{theme}-{language}");

        Assert.False(beforeVisible);
        Assert.False(beforeWarning);
        Assert.Equal(chinese ? "無" : "None", noneLabel);
        Assert.Equal(0, noneToggleCount);
        Assert.True(dropdownOpen);
        Assert.Equal(PlacementMode.Top, placement);
        Assert.Equal(3, captions);
        Assert.False(offChecked);
        Assert.Equal(0, offMethodCount);
        Assert.True(onChecked);
        Assert.Equal("checksum32", onMethod);
        Assert.Equal(Size(16, 262160), onSize);
        Assert.Equal(chinese ? "可繼續 · crc32 尚未對過真實樣本" : "Ready · crc32 not yet matched to a real sample", Status(host).Text);
        Assert.True(Icon(host).IsEffectivelyVisible);
        Assert.True(Confirm(host).IsEnabled);
    }
}
