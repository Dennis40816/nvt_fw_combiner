// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Standard source envelopes retain binding-scoped preservation without inventing header locations.</summary>
public sealed partial class IcIntegrityPreservationTests
{
    /// <summary>All six bindings preserve DP/TP provenance; raw and unbound layouts remain unknown.</summary>
    [Theory]
    [InlineData("nt51950", "256k")]
    [InlineData("nt51950", "512k")]
    [InlineData("nt51950", "1024k")]
    [InlineData("nt51951", "256k")]
    [InlineData("nt51951", "512k")]
    [InlineData("nt51951", "1024k")]
    public void StandardMerge5195xPreservationRequiresItsExactBinding(string ic, string capacity)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(capacity);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = catalog.Ics["ic/" + ic + ".yaml"];
        IcRuleBinding binding = facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-" + capacity];
        IcPlanBinding link = Assert.Single(binding.Plans);
        IcLayout raw = facts.Layouts[link.LayoutId];

        IcLayout selected = IcRuleBinder.IntegrityLayout(raw, link, catalog.Rules[binding.RuleId], facts, catalog.Invocations);
        IcLayout unbound = IcRuleBinder.IntegrityLayout(raw, link with { Integrity = [] });

        IcIntegrity preserved = Assert.Single(selected.Integrity, static item => item.Id == "header-crc");
        Assert.Equal("preserve", preserved.Kind);
        Assert.Equal(["dp-input", "tp-input"], preserved.Sources);
        Assert.Empty(preserved.WriteLocations);
        Assert.Empty(preserved.ReadLocations);
        Assert.Empty(preserved.ProcessorStages);
        Assert.Equal("unknown", Assert.Single(raw.Integrity, static item => item.Id == "header-crc").Kind);
        Assert.Equal("unknown", Assert.Single(unbound.Integrity, static item => item.Id == "header-crc").Kind);
        Assert.NotEmpty(IcMetadataProjector.UnknownIntegrityErrors(unbound));
        Assert.Empty(IcMetadataProjector.UnknownIntegrityErrors(selected));
    }

    /// <summary>Selected LDC is preserved by the exact immutable overlay proof without certifying its CRC.</summary>
    [Theory]
    [InlineData("256k")]
    [InlineData("512k")]
    [InlineData("1024k")]
    public void StandardMergeSelectedLdcPreservesImmutableSourceProvenance(string capacity)
    {
        ArgumentNullException.ThrowIfNull(capacity);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = catalog.Ics["ic/nt51951.yaml"];
        IcRuleBinding binding = facts.Bindings["nt51951-standard-merge-dp-perspective@nt51951-standard-merge-" + capacity];
        IcRuleSelection selected = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51951", binding.Id,
            new Dictionary<string, IcFactValue> { ["dp-input"] = IcFactValue.Boolean(true), ["ldc-input"] = IcFactValue.Boolean(true) }));

        IcIntegrity preserved = Assert.Single(selected.Layout.Integrity, static item => item.Id == "header-crc");
        Assert.Equal("preserve", preserved.Kind);
        Assert.Equal(["dp-input", "ldc-input", "tp-input"], preserved.Sources);
        Assert.Empty(preserved.WriteLocations);
        Assert.Empty(preserved.ProcessorStages);
        Assert.Empty(IcMetadataProjector.UnknownIntegrityErrors(selected.Layout));
        Assert.Equal("unknown", Assert.Single(facts.Layouts[selected.Layout.Id].Integrity, static item => item.Id == "header-crc").Kind);
    }
}
