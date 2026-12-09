// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Checks optional Standard and closed AB NT51951 LDC authoring through the production host.</summary>
public sealed partial class HeadlessInputSlotInspectionContractTests
{
    /// <summary>The production authoring owner offers optional LDC while requiring only DP/TP.</summary>
    [Theory]
    [InlineData(0x40000, "nt51951-standard-merge-256k")]
    [InlineData(0x80000, "nt51951-standard-merge-512k")]
    [InlineData(0x100000, "nt51951-standard-merge-1024k")]
    public void OptionalLdcStandardAuthoringOffersLdcWithoutRequiringIt(int length, string map)
    {
        ReloadCatalog();
        IStandardMergeAuthoring owner = _host.Services.StandardMergeAuthoring;

        CompiledAuthoringSelectionSnapshot selection = owner.ResolveCapturedDpSelection("NT51951",
            new byte[length], ["dp-input", "tp-input"], new AuthoringRevision(1));

        Assert.Equal(["dp-input", "ldc-input", "tp-input"], owner.GetInputAddressSpaces("NT51951").Order(StringComparer.Ordinal));
        Assert.Equal(["dp-input", "tp-input"], owner.GetRequiredAddressSpaces("NT51951").Order(StringComparer.Ordinal));
        _ = Assert.Single(selection.Slots, static slot => slot.SlotId == "ldc-input");
        AuthoringCapabilityRoute route = Assert.Single(selection.Catalog.Routes);
        Assert.Equal(map, route.Identity.MapVariant);
        Assert.Equal(["dp-input", "tp-input"], route.SlotDefinitions.Select(static slot => slot.DefinitionId).Order(StringComparer.Ordinal));
        CompiledAuthoringSelectionSnapshot selected = owner.ResolveCapturedDpSelection("NT51951",
            new byte[length], ["dp-input", "tp-input", "ldc-input"], new AuthoringRevision(2));
        AuthoringCapabilityRoute selectedRoute = Assert.Single(selected.Catalog.Routes);
        Assert.Equal(map, selectedRoute.Identity.MapVariant);
        Assert.Equal(["dp-input", "ldc-input", "tp-input"], selectedRoute.SlotDefinitions
            .Select(static slot => slot.DefinitionId).Order(StringComparer.Ordinal));
    }

    /// <summary>The closed NT51951 1024k AB Merge route neither offers nor requires an LDC input.</summary>
    [Fact]
    public void ClosedLdcAbMergeAuthoringHasNoSelectableOrRequiredLdc()
    {
        ReloadCatalog();

        CompiledAuthoringSelectionSnapshot selection = _host.Services.AbMergeAuthoring.GetAuthoringSnapshot(
            "NT51951", null, [], new Dictionary<string, FileStamp>(), new AuthoringRevision(1));

        Assert.Equal(["dp-ab-input", "tp-a-input", "tp-b-input"],
            selection.InputBindings.Select(static binding => binding.SlotId).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(selection.Slots, static slot => slot.SlotId == "ldc-input");
        AuthoringCapabilityRoute route = Assert.Single(selection.Catalog.Routes);
        Assert.Equal("nt51951-ab-merge-1024k", route.Identity.MapVariant);
        Assert.DoesNotContain(route.SlotDefinitions, static slot => slot.DefinitionId == "ldc-input");
    }

    /// <summary>Both bank routes retain the production discovery input list with no LDC slot.</summary>
    [Theory]
    [InlineData("single", "1-ic")]
    [InlineData("cascade", "2-ic")]
    public void ClosedLdcBankAuthoringHasNoSelectableOrRequiredLdc(string number, string count)
    {
        ReloadCatalog();
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.CtrlRamReplace, count, "nt51951-ab-merge-1024k");

        CtrlRamInspectionDisplay display = _host.Services.CtrlRamAuthoring.GetDiscoveryDisplay("NT51951", number);
        ResolvedCapabilityRoute route = Assert.Single(_host.Catalog.GetCurrentSnapshot().DynamicRoutes,
            route => route.Identity == identity);

        Assert.DoesNotContain(display.InputSlots, static slot => slot.SlotId == "ldc-input");
        Assert.NotEmpty(display.InputSlots);
        Assert.Equal(identity.RouteId, route.Identity.RouteId);
    }
}
