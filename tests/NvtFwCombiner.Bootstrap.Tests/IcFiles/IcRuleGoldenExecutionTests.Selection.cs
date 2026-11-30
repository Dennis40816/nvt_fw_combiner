// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins the live runtime source slots after fixed-source retirement.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>A CtrlRAM source belongs to the runtime plan on both certified address-space views.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k")]
    public void RuntimeInputSlotsBelongToTheLiveRuntimePlan(string map)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection runtime = InventorySelection(catalog, "nt51926-ctrlram-replace-fw141-runtime-cascade@" + map);
        string[] runtimeSlots = ["reference-base", "ctrlram-source"];

        Assert.True(AcceptsInputSlots(runtime, runtimeSlots));
        Assert.Equal(runtimeSlots, runtime.Plan.UsesInputs);
        Assert.False(AcceptsInputSlots(runtime, ["reference-base", "normal-ctrlram-input"]));
    }

    private static IcRuleSelection InventorySelection(IcRuleCatalog catalog, string binding)
    {
        IcRuleInventorySelection seed = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes()
            .SelectMany(static route => route.Selections), seed => seed.Binding == binding);
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51926", binding, seed.Facts)).Value;
    }
}
