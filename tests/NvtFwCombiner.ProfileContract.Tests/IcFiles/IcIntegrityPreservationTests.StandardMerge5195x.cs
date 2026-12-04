// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Standard source envelopes retain binding-scoped preservation without inventing header locations.</summary>
public sealed partial class IcIntegrityPreservationTests
{
    /// <summary>Only the declared 256k binding preserves bytes; raw and unbound layouts remain unknown.</summary>
    [Theory]
    [InlineData("nt51950")]
    [InlineData("nt51951")]
    public void StandardMerge5195xPreservationRequiresItsExactBinding(string ic)
    {
        ArgumentNullException.ThrowIfNull(ic);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = catalog.Ics["ic/" + ic + ".yaml"];
        IcRuleBinding binding = facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-256k"];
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
        Assert.Empty(Assert.Single(facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-512k"].Plans).Integrity);
        Assert.Empty(Assert.Single(facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-1024k"].Plans).Integrity);
    }
}
