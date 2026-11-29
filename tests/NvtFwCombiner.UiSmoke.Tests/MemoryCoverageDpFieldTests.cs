using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Canonical AB route facts survive projection into the production output layout panel.</summary>
public sealed class MemoryCoverageDpFieldTests
{
    /// <summary>Switching banks retains the localized DP field label and its original flash range.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbDpTechnicalDisclosureIncludesDeclaredFieldInBothBanks(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-dp-panel-fields");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
            workspace, chinese: chinese);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host, AbCtrlRamBankSelection.Both);
        foreach (bool bankB in new[] { false, true, false })
        {
            RadioButton bank = Assert.Single(host.Panel.GetVisualDescendants().OfType<RadioButton>(),
                button => AutomationProperties.GetAutomationId(button) == (bankB ? "OutputLayout.Bank.B" : "OutputLayout.Bank.A"));
            Assert.True(bank.Focus(NavigationMethod.Tab));
            host.Window.KeyPress(bankB ? Key.End : Key.Home, RawInputModifiers.None,
                bankB ? PhysicalKey.End : PhysicalKey.Home, null);
            host.Window.KeyRelease(bankB ? Key.End : Key.Home, RawInputModifiers.None,
                bankB ? PhysicalKey.End : PhysicalKey.Home, null);
            host.Render();
            Assert.Equal(bankB, host.Shell.Replace.IsViewingCtrlRamBankB);
            Assert.Equal(bankB, Assert.IsType<OutputLayoutBankDisplay>(host.Model.Bank).IsViewingBankB);
            Assert.Same(host.Shell.Replace.OutputLayout.Current.Panel, host.Panel.Model);

            long start = bankB ? 0x40000 : 0;
            MemoryCoverageSegmentViewModel dp = Assert.Single(host.Shell.Replace.CtrlRamOverview,
                item => item.ContentRole == MemoryContentRole.Dp);
            Assert.Equal(start, dp.RangeStart);
            Assert.Equal(start + 0x7000, dp.RangeEndExclusive);
            string expected = bankB ? "flash [0x4401A,0x4401D)" : "flash [0x401A,0x401D)";
            MemoryRegionFact field = Assert.Single(dp.ProcessingFacts, fact => fact.Value == expected);
            Assert.Contains(bankB ? "b-cmi-dp-version" : "a-cmi-dp-version", field.Label, StringComparison.Ordinal);
            Assert.DoesNotContain(host.Shell.Replace.CtrlRamOverview, item =>
                (item.RangeStart == start + 0x401A) && (item.RangeEndExclusive == start + 0x401D));
            Assert.Contains(dp, host.Model.ContextRows);

            // Unnamed base context has no row, so the DP facts must stay reachable from a listed one.
            MemoryCoverageSegmentViewModel member = host.Model.Rows.SelectMany(static row => row.Members).First(item =>
                (item.AddressSpaceId == dp.AddressSpaceId) && (item.RangeStart < dp.RangeEndExclusive) &&
                (dp.RangeStart < item.RangeEndExclusive));
            host.Open(member);
            Control body = OutputLayoutPanelTestHost.Body(host.RowFor(member));
            Button technical = Assert.Single(body.GetVisualDescendants().OfType<Button>(),
                static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
            Control disclosure = OutputLayoutPanelTestHost.Body(technical);
            Assert.False(disclosure.IsVisible);
            Assert.True(technical.Focus(NavigationMethod.Tab));
            host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            host.Render();
            Assert.True(disclosure.IsEffectivelyVisible);
            Assert.Contains(disclosure.GetVisualDescendants().OfType<TextBlock>(), block =>
                block.IsEffectivelyVisible && (block.Text == dp.DisplayTitle) && (block.Bounds.Width > 0));
            Assert.Contains(disclosure.GetVisualDescendants().OfType<Grid>(), factRow =>
                factRow.Children.OfType<TextBlock>().Any(block =>
                    block.IsEffectivelyVisible && (block.Text == field.Label) && (block.Bounds.Width > 0)) &&
                factRow.Children.OfType<TextBlock>().Any(block =>
                    block.IsEffectivelyVisible && (block.Text == expected) && (block.Bounds.Width > 0)));
        }
    }
}
