using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Infrastructure.Tests.Composition;

/// <summary>Tests the one selector that every flow uses to pick the postbuild profile and the TP flash map.</summary>
public sealed partial class BuiltInCommonFwSelectorTests
{
    /// <summary>NT51925 Common FW 1.x selects the owner-declared first slot.</summary>
    [Theory]
    [InlineData("1.0.0")]
    [InlineData("1.4.1")]
    [InlineData("1.255.255")]
    public void TrySelectNt51925Common1xSelectsFirstMap(string commonFwVersion)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51925", true, commonFwVersion,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.Equal(1, selection!.TpFlashMap!.EffectiveCommonFwVersion.Major);
        Assert.Equal(1, selection.PostbuildProfile!.EffectiveCommonFwVersion.Major);
    }

    /// <summary>NT51925 Common FW 2.0.0 and later selects the owner-declared second slot.</summary>
    [Theory]
    [InlineData("2.0.0")]
    [InlineData("2.4.99")]
    [InlineData("2.5.0")]
    [InlineData("3.0.0")]
    [InlineData("255.255.255")]
    public void TrySelectNt51925Common2xAndLaterSelectsSecondMap(string commonFwVersion)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51925", true, commonFwVersion,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.Equal(2, selection!.TpFlashMap!.EffectiveCommonFwVersion.Major);
        Assert.Equal(2, selection.PostbuildProfile!.EffectiveCommonFwVersion.Major);
    }

    /// <summary>An unreadable or missing version is refused for NT51925 without choosing a layout.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("2.0")]
    public void Nt51925UnreadableVersionIsRefused(string? commonFwVersion)
    {
        Assert.False(BuiltInCommonFwSelector.TrySelect("NT51925", false, commonFwVersion,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(selection);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown, issue!.Code);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
    }

    /// <summary>A version below the minimum is refused for NT51925 before any map is chosen.</summary>
    [Fact]
    public void Nt51925VersionBelowMinimumIsRefused()
    {
        Assert.False(BuiltInCommonFwSelector.TrySelect("NT51925", true, "0.9.9", out _, out CompositionIssue? issue));

        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported, issue!.Code);
    }

    /// <summary>The same selection must reach the postbuild profile and the TP map of NT51926 for both Common FW lines.</summary>
    [Theory]
    [InlineData("1.4.1", 1)]
    [InlineData("1.255.255", 1)]
    [InlineData("2.0.0", 2)]
    [InlineData("255.255.255", 2)]
    public void Nt51926SelectsItsPostbuildProfileAndTheSoleMap(string commonFwVersion, int expectedMajor)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51926", true, commonFwVersion,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.Equal(expectedMajor, selection!.PostbuildProfile!.EffectiveCommonFwVersion.Major);
        Assert.True(BuiltInTpFlashMapCatalog.TryFind("NT51926", out TpFlashMapProfile? sole));
        Assert.Same(sole, selection.TpFlashMap);
    }

    /// <summary>Every shipped IC other than NT51925 keeps its sole entry at supported versions.</summary>
    [Fact]
    public void EveryOtherShippedIcKeepsItsSoleMapAtSupportedVersions()
    {
        string[] versions = ["2.0.0", "255.255.255"];
        foreach (string icId in BuiltInTpFlashMapCatalog.IcIds.Where(static id => id != "NT51925"))
        {
            Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? sole));
            foreach (string version in versions)
            {
                Assert.Same(sole, BuiltInCommonFwSelector.FindTpFlashMap(icId, version));
            }

            Assert.Same(sole, BuiltInCommonFwSelector.FindTpFlashMap(icId, null));
        }
    }

    /// <summary>The display lookup shows no map instead of an unverified one when the selection is refused.</summary>
    [Theory]
    [InlineData("0.9.9")]
    [InlineData(null)]
    [InlineData("invalid")]
    public void DisplayLookupShowsNoMapForARefusedNt51925Version(string? commonFwVersion)
    {
        Assert.Null(BuiltInCommonFwSelector.FindTpFlashMap("NT51925", commonFwVersion));
    }

    /// <summary>An IC with one map keeps showing it for a readable version below the minimum, as before.</summary>
    [Fact]
    public void DisplayLookupKeepsTheSoleMapBelowTheMinimumVersion()
    {
        foreach (string icId in BuiltInTpFlashMapCatalog.IcIds.Where(static id =>
            id is "NT51917" or "NT51923" or "NT51926" or "NT51927" or "NT51928"))
        {
            Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? sole));
            Assert.Same(sole, BuiltInCommonFwSelector.FindTpFlashMap(icId, "0.9.9"));
        }
    }

    /// <summary>
    /// A planner that needs map regions must stop when the selection is refused and no map remains. This is the
    /// guard that keeps a retained capability from being reused after the Base moves into a "not provided" range.
    /// </summary>
    [Theory]
    [InlineData("NT51925", "0.9.9")]
    [InlineData("NT51925", "invalid")]
    [InlineData("NT51925", null)]
    public void PlannerMustRefuseWhenAnIcHasNoMapForTheSelection(string icId, string? commonFwVersion)
    {
        bool selected = BuiltInCommonFwSelector.TrySelect(icId, commonFwVersion is not null, commonFwVersion,
            out _, out CompositionIssue? issue);
        TpFlashMapProfile? tpFlashMap = BuiltInCommonFwSelector.FindTpFlashMap(icId, commonFwVersion);

        Assert.False(selected);
        Assert.NotNull(issue);
        Assert.True(BuiltInCommonFwSelector.MustRefuseWithoutTpRegions(icId, selected, tpFlashMap));
    }

    /// <summary>Supported ICs, a selected map and an IC without any slot keep planning as before.</summary>
    [Fact]
    public void PlannerKeepsPlanningWhenAMapRemainsOrTheIcHasNoSlot()
    {
        TpFlashMapProfile? sole = BuiltInCommonFwSelector.FindTpFlashMap("NT51926", "1.4.1");

        Assert.NotNull(sole);
        Assert.False(BuiltInCommonFwSelector.MustRefuseWithoutTpRegions("NT51926", true, sole));
        // A refused postbuild profile with a map left keeps the earlier behavior.
        Assert.False(BuiltInCommonFwSelector.MustRefuseWithoutTpRegions("NT51926", false, sole));
        Assert.False(BuiltInCommonFwSelector.MustRefuseWithoutTpRegions("NT00000", false, null));
    }

    /// <summary>An IC without a TP flash-map entry still resolves its postbuild profile and gets no map.</summary>
    [Fact]
    public void UnknownIcWithoutAnyEntryIsRefusedByThePostbuildCatalog()
    {
        Assert.False(BuiltInCommonFwSelector.TrySelect("NT00000", true, "1.0.0", out _, out CompositionIssue? issue));

        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildProfileMissing, issue!.Code);
        Assert.Null(BuiltInCommonFwSelector.FindTpFlashMap("NT00000", "1.0.0"));
    }
}
