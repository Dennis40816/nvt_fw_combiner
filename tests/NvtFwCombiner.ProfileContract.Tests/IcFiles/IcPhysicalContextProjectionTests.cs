// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Physical context projection uses declared topology facts and refuses missing authority.</summary>
public sealed class IcPhysicalContextProjectionTests
{
    /// <summary>Missing topology declarations or selected count facts never acquire a default.</summary>
    [Theory]
    [InlineData("declaration")]
    [InlineData("count")]
    [InlineData("kind")]
    public void PhysicalProjectionRefusesMissingTopologyFacts(string changedFact)
    {
        IcRuleSelection selection = Selection(changedFact);

        IcFileResult<IcPhysicalMapCompilationContext>.Failure result = Assert.IsType<IcFileResult<IcPhysicalMapCompilationContext>.Failure>(
            IcContractProjector.ProjectPhysicalContext(selection, Identity(), "map"));

        Assert.Equal("Context.TopologyRequirement", result.Error.Subject);
    }

    /// <summary>The selected count must satisfy the declaration and any explicit caller selection.</summary>
    [Theory]
    [InlineData("outside")]
    [InlineData("selection")]
    public void PhysicalProjectionRefusesContradictoryTopology(string changedFact)
    {
        IcRuleSelection selection = Selection(changedFact);
        TopologySelection? topology = changedFact == "selection"
            ? new TopologySelection(3, "three", TopologySelectionSource.Requested, "ic-count") : null;

        IcFileResult<IcPhysicalMapCompilationContext>.Failure result = Assert.IsType<IcFileResult<IcPhysicalMapCompilationContext>.Failure>(
            IcContractProjector.ProjectPhysicalContext(selection, Identity(), "map", topology));

        Assert.Equal("Context.Topology", result.Error.Subject);
    }

    /// <summary>A declared count does not manufacture a caller-requested topology.</summary>
    [Fact]
    public void PhysicalProjectionDoesNotInventARequestedCount()
    {
        IcPhysicalMapCompilationContext context = IcFileAssertions.Success(
            IcContractProjector.ProjectPhysicalContext(Selection(), Identity(), "map"));

        Assert.Null(context.TopologyRequirement);
        Assert.Null(context.TopologySelection);
    }

    /// <summary>An explicit caller request retains its complete identity and declared count requirement.</summary>
    [Fact]
    public void PhysicalProjectionRetainsTheExplicitRequestedCount()
    {
        TopologySelection requested = new(2, "two", TopologySelectionSource.Requested, "ic-count");

        IcPhysicalMapCompilationContext context = IcFileAssertions.Success(
            IcContractProjector.ProjectPhysicalContext(Selection(), Identity(), "map", requested));

        Assert.Equal(TopologyRequirement.RequireExactCount(2), context.TopologyRequirement);
        Assert.Same(requested, context.TopologySelection);
    }

    /// <summary>A relocation instance identifies scalar rebasing, while the bank id owns physical geometry.</summary>
    [Fact]
    public void PhysicalProjectionUsesTheBankRegionInsteadOfItsRelocationInstance()
    {
        IcRuleSelection original = Selection();
        IcRuleSelection selection = original with
        {
            Layout = original.Layout with
            {
                Banks = [new IcBank("root", 0) { RegionInstance = "placement" }],
                PhysicalRegions = [original.Layout.Regions["root"]],
            },
        };

        IcPhysicalMapCompilationContext context = IcFileAssertions.Success(
            IcContractProjector.ProjectPhysicalContext(selection, Identity(), "map"));

        Assert.Equal(new IcPhysicalBankContext("root", "root", new ByteRange(0, 8)), Assert.Single(context.Banks));
    }

    /// <summary>A correct relocation instance cannot conceal an absent bank region or an incorrect bank start.</summary>
    [Theory]
    [InlineData("missing", 0)]
    [InlineData("root", 1)]
    public void PhysicalProjectionRefusesMissingOrDisplacedBankRegions(string bankId, long start)
    {
        IcRuleSelection original = Selection();
        IcRuleSelection selection = original with
        {
            Layout = original.Layout with
            {
                Banks = [new IcBank(bankId, start) { RegionInstance = "root" }],
                PhysicalRegions = [original.Layout.Regions["root"]],
            },
        };

        IcFileError error = Assert.IsType<IcFileResult<IcPhysicalMapCompilationContext>.Failure>(
            IcContractProjector.ProjectPhysicalContext(selection, Identity(), "map")).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("Context.Banks[" + bankId + "]", error.Subject);
    }

    private static IcRuleSelection Selection(string? changedFact = null)
    {
        SourceMark mark = new(1, 1);
        IcRegion root = new("root", "flash", new ByteRange(0, 8), "image", "system", null, "explicit", 1, "map", mark);
        IcLayout layout = new("layout", new IcExtent(8, null, null),
            ImmutableDictionary<string, IcRegion>.Empty.Add("root", root),
            [], [],
            [], [], [], [], [], [], mark);
        IcRuleBinding binding = new("binding", ["member"], "rule", [], [], mark);
        IcTopology? topology = changedFact == "declaration" ? null : new IcTopology("numeric", 1, 4);
        IcFacts ic = new("ic/synthetic.yaml", ["member"], topology,
            ImmutableDictionary<string, IcLayout>.Empty.Add("layout", layout),
            ImmutableDictionary<string, IcRuleBinding>.Empty.Add("binding", binding));
        IcRulePlan plan = new("plan", ExperienceIds.StandardMerge, [],
            new IcInitial(IcInitialKind.Blank, 0, null, new IcExtent(8, null, null), null, null),
            [], [], [], [], [], [], mark);
        ImmutableDictionary<string, IcFactValue> facts = changedFact == "count"
            ? []
            : ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", changedFact == "kind"
                ? IcFactValue.String("2") : IcFactValue.Integer(changedFact == "outside" ? 5 : 2));
        return new(ic, binding, layout, plan, new IcNaming("naming", "synthetic.bin", false, []), facts);
    }

    private static IcCompilationIdentity Identity()
    {
        string digest = new('a', 64);
        IcSourceReceipt receipt = new(digest, new IcTreeSourceIdentity(digest, 1, 1),
            "ic/synthetic.yaml", digest, digest);
        return new(receipt, "binding", "rule", "plan", "naming", "layout", "member");
    }
}
