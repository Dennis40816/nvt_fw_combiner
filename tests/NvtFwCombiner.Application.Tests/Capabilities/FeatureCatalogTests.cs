// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Checks user override precedence for applicable features.</summary>
public sealed class FeatureCatalogTests
{
    private const string Ic = "NT51929";
    private static readonly FeatureDefinition VersionEdit = new("NfcFirmwareVersionEdit", "NVT", FeatureScope.Plan,
        [Ic], true, []);
    private static readonly FeatureDefinition MergeFill = new("NfcMergeFill", "NVT", FeatureScope.Plan,
        [Ic], true, ImmutableDictionary<string, bool>.Empty.Add(Ic, false));
    private static readonly ImmutableDictionary<string, bool> Overrides = ImmutableDictionary<string, bool>.Empty
        .Add(VersionEdit.Id, false)
        .Add("NfcTpHeaderRelocation", false);

    /// <summary>The production flag ignores even a populated override map.</summary>
    [Fact]
    public void UserOverridesAreIgnoredByDefault()
    {
        FeatureState state = FeatureCatalog.Resolve(VersionEdit, Ic, Overrides);

        Assert.True(state.Enabled);
        Assert.False(state.DisabledByUser);
    }

    /// <summary>A required feature stays enabled despite both disable requests.</summary>
    [Fact]
    public void RequiredFeatureIgnoresIcAndUserDisables()
    {
        FeatureDefinition required = new("NfcTpHeaderRelocation", "NVT", FeatureScope.Plan,
            [Ic], null, ImmutableDictionary<string, bool>.Empty.Add(Ic, false));

        FeatureState state = FeatureCatalog.Resolve(required, Ic, Overrides, allowUserFeatureOverrides: true);

        Assert.True(state.Enabled);
        Assert.False(state.DisabledByUser);
    }

    /// <summary>A user disable is distinguishable from an IC default.</summary>
    [Fact]
    public void UserCanDisableOptionalFeature()
    {
        FeatureState state = FeatureCatalog.Resolve(VersionEdit, Ic, Overrides, allowUserFeatureOverrides: true);

        Assert.False(state.Enabled);
        Assert.True(state.DisabledByUser);
    }

    /// <summary>Overrides for other IDs leave the per-IC default in effect.</summary>
    [Fact]
    public void MissingUserOverridePreservesIcDefault()
    {
        FeatureState state = FeatureCatalog.Resolve(MergeFill, Ic, Overrides, allowUserFeatureOverrides: true);

        Assert.False(state.Enabled);
        Assert.False(state.DisabledByUser);
    }

    /// <summary>A user enable takes precedence over a disabled IC default.</summary>
    [Fact]
    public void UserCanEnableOptionalFeatureDisabledByIc()
    {
        FeatureState state = FeatureCatalog.Resolve(MergeFill, Ic, Overrides.Add(MergeFill.Id, true),
            allowUserFeatureOverrides: true);

        Assert.True(state.Enabled);
        Assert.False(state.DisabledByUser);
    }
}
