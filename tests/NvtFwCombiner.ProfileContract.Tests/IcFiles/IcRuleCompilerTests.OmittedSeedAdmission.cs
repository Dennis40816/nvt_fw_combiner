// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Isolates declaration coverage, alias identity and inherited seed authority.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>A minimum shorter than the seed cannot prove absent source coverage.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void OmittedSeedBeyondDeclaredMinimumIsRefused(long minimum)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { MinimumLength = minimum };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A declared input capacity may exceed the whole canonical seed range.</summary>
    [Fact]
    public void OmittedSeedWithinLargerDeclaredSizeIsAdmitted()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { Sizes = [0x100000], MinimumLength = null };
        IcRegion region = selection.Layout.Regions["seed-region"] with { Range = new ByteRange(0, 0x80000) };
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem(input.Id, input),
                Regions = selection.Layout.Regions.SetItem(region.Id, region),
                Size = new IcExtent(0x100000, null, null),
            },
            Plan = selection.Plan with
            {
                Initial = selection.Plan.Initial with { Length = new IcExtent(0x100000, null, null) },
            },
        };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(OverlapPolicy.Reject, Assert.Single(compiled.Plan.OrderedOperations).OverlapPolicy);
    }

    /// <summary>A source seed outside every declared size cannot supply coverage.</summary>
    [Fact]
    public void OmittedSeedOutsideEveryDeclaredSizeIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { Sizes = [2, 3], MinimumLength = null };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>Missing length evidence cannot be manufactured from the range to prove.</summary>
    [Fact]
    public void OmittedSeedWithoutDeclaredLengthIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { MinimumLength = null };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>Every ancestor must permit the seed even when its direct region is explicit.</summary>
    [Theory]
    [InlineData("hidden", 1)]
    [InlineData("read-only", 1)]
    [InlineData("hidden", 2)]
    [InlineData("read-only", 2)]
    public void OmittedSeedWithProtectedAncestorIsRefused(string access, int depth)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion seed = selection.Layout.Regions["seed-region"] with { Parent = "parent" };
        IcRegion parent = seed with
        {
            Id = "parent",
            Range = new ByteRange(0, 9),
            Access = depth == 1 ? access : "explicit",
            Parent = "root",
        };
        IcRegion root = parent with
        {
            Id = "root",
            Range = new ByteRange(0, 10),
            Access = depth == 2 ? access : "explicit",
            Parent = null,
        };
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(seed.Id, seed).Add(parent.Id, parent).Add(root.Id, root),
                Size = new IcExtent(10, null, null),
            },
            Plan = selection.Plan with { Initial = selection.Plan.Initial with { Length = new IcExtent(10, null, null) } },
        };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>An operation alias in a different endpoint space cannot borrow map authority.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OmittedSeedAliasInWrongSpaceIsRefused(bool source)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion alias = selection.Layout.Regions["seed-region"] with
        {
            Id = "alias",
            Space = "unrelated-space",
            Origin = "operation",
            Access = null,
        };
        IcStep seed = selection.Plan.Steps[0] with
        {
            From = new IcEndpoint.Region("seed-input", source ? alias.Id : "seed-region", 0, null, selection.Plan.Mark),
            To = new IcEndpoint.Region("output-image", source ? "seed-region" : alias.Id, 0, null, selection.Plan.Mark),
        };
        selection = selection with
        {
            Layout = selection.Layout with { Regions = selection.Layout.Regions.Add(alias.Id, alias) },
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
        };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A bound input cannot count as absent even when its present fact is missing.</summary>
    [Fact]
    public void OmittedSeedWithBindingButAbsentFactIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        request = request with { Inputs = [.. request.Inputs, new IcResolvedInput("seed-binding", "seed-input", 8)] };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A condition for another absent input does not prove absence caused this seed's inactivity.</summary>
    [Fact]
    public void OmittedSeedConditionForAnotherInputIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcStep seed = selection.Plan.Steps[0] with
        {
            When = new IcWhen([new WhenCondition<IcFactValue>.Present("another-input", selection.Plan.Mark)]),
        };
        selection = selection with { Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A skipped equality condition does not constitute the declared single-present guard.</summary>
    [Fact]
    public void OmittedSeedWithoutPresentConditionIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcStep seed = selection.Plan.Steps[0] with
        {
            When = new IcWhen([new WhenCondition<IcFactValue>.EqualTo("enabled", IcFactValue.Boolean(true), selection.Plan.Mark)]),
        };
        selection = selection with
        {
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
            Facts = selection.Facts.SetItem("enabled", IcFactValue.Boolean(false)),
        };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>Aliases with multiple equal canonical candidates cannot choose an authority.</summary>
    [Fact]
    public void OmittedSeedAliasWithAmbiguousCanonicalRegionIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion region = selection.Layout.Regions["seed-region"];
        IcStep seed = selection.Plan.Steps[0] with
        {
            From = new IcEndpoint.Region("seed-input", "source-alias", 0, null, selection.Plan.Mark),
            To = new IcEndpoint.Region("output-image", "target-alias", 0, null, selection.Plan.Mark),
        };
        selection = selection with
        {
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions
                    .Add("duplicate", region with { Id = "duplicate" })
                    .Add("source-alias", region with { Id = "source-alias", Space = "seed-input", Origin = "operation", Access = null })
                    .Add("target-alias", region with { Id = "target-alias", Space = "output-image", Origin = "operation", Access = null }),
            },
        };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>An explicit ancestor preserves the child's whole-region seed authority.</summary>
    [Fact]
    public void OmittedSeedWithWritableAncestorIsAdmitted()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion seed = selection.Layout.Regions["seed-region"] with { Parent = "root" };
        IcRegion root = seed with { Id = "root", Parent = null, Range = new ByteRange(0, 9) };
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(seed.Id, seed).Add(root.Id, root),
                Size = new IcExtent(9, null, null),
            },
            Plan = selection.Plan with { Initial = selection.Plan.Initial with { Length = new IcExtent(9, null, null) } },
        };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(OverlapPolicy.Reject, Assert.Single(compiled.Plan.OrderedOperations).OverlapPolicy);
    }
}
