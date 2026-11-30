// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects native baseline role projections independently of processor execution.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    /// <summary>Native TP references use the certified artifact name for both alias and explicit recipes.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void NativeTpBaseBindingUsesDeclaredArtifact(string ic)
    {
        (IcRuleInventoryRoute route, JsonElement recipe) = NativeRecipe(ic, "fw1x-cascade-tp-work");
        PreparedInputs inputs = new(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tp-firmware-input"] = "inputs/tp.bin",
            ["replace-ctrlram-normal"] = "inputs/normal.bin",
            ["replace-ctrlram-vn"] = "inputs/vn.bin",
            ["replace-ctrlram-diff"] = "inputs/diff.bin",
        }, []);

        Dictionary<string, string> paths = BindPaths(route, recipe, inputs, ExperienceIds.CtrlRamReplace);

        Assert.Equal(4, paths.Count);
        Assert.Equal("inputs/tp.bin", paths[CompositionSlotIds.ReplaceBase]);
        Assert.Equal("inputs/normal.bin", paths["replace-ctrlram-normal"]);
        Assert.Equal("inputs/vn.bin", paths["replace-ctrlram-vn"]);
        Assert.Equal("inputs/diff.bin", paths["replace-ctrlram-diff"]);
    }

    /// <summary>The full Flash intermediate binds the original DP and TP artifacts to distinct canonical slots.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void NativeFullFlashBaseUsesDeclaredDpAndTpArtifacts(string ic)
    {
        (IcRuleInventoryRoute route, JsonElement recipe) = NativeRecipe(ic, "fw1x-cascade-full-flash");
        Dictionary<string, string> originals = new(StringComparer.Ordinal)
        {
            ["initial-code-input"] = "inputs/dp.bin",
            ["tp-firmware-input"] = "inputs/tp.bin",
        };

        Dictionary<string, string> paths = BaseBuildPaths(route, recipe, originals);

        Assert.Equal(2, paths.Count);
        Assert.Equal("inputs/dp.bin", paths["dp-input"]);
        Assert.Equal("inputs/tp.bin", paths["tp-input"]);
        Assert.Equal(2, paths.Values.Distinct(StringComparer.Ordinal).Count());
    }

    private static (IcRuleInventoryRoute Route, JsonElement Recipe) NativeRecipe(string ic, string suffix)
    {
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), row =>
            row.IcId == ic && row.RouteId.EndsWith(suffix, StringComparison.Ordinal));
        JsonElement recipe = Assert.Single(ReadJson("docs", "references", "g0-output-baseline", "recipes.json")
            .GetProperty("recipes").EnumerateArray(), row => Text(row, "routeId") == route.RouteId);
        return (route, recipe);
    }
}
