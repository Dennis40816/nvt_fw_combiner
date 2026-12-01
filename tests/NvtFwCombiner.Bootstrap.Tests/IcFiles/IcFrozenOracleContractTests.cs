// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves frozen inventory and value checks fail when their contracts are violated.</summary>
public sealed class IcFrozenOracleContractTests
{
    /// <summary>Only object property order is canonicalized; sequence order remains significant.</summary>
    [Fact]
    public void CanonicalHashesIgnorePropertyOrderAndPreserveSequenceOrder()
    {
        using JsonDocument first = JsonDocument.Parse("{\"b\":[1,2],\"a\":0}");
        using JsonDocument reordered = JsonDocument.Parse("{\"a\":0,\"b\":[1,2]}");
        using JsonDocument changed = JsonDocument.Parse("{\"a\":0,\"b\":[2,1]}");

        Assert.Equal(IcFrozenOracle.Digest(first.RootElement), IcFrozenOracle.Digest(reordered.RootElement));
        Assert.NotEqual(IcFrozenOracle.Digest(first.RootElement), IcFrozenOracle.Digest(changed.RootElement));
    }

    /// <summary>A complete synthetic model exercises admission without creating firmware or persisted expectations.</summary>
    [Fact]
    public void CompleteSyntheticInventoryIsAdmitted()
    {
        ImmutableArray<IcFrozenGroup> groups = SyntheticGroups();

        IcFrozenOracle.ValidateInventory(groups, IcRuleRouteComparisonFixture.LoadRoutes());
    }

    /// <summary>Empty placeholders cannot be mistaken for a successful frozen comparison.</summary>
    [Fact]
    public void EmptyRouteListsAreRefused()
    {
        ImmutableArray<IcFrozenGroup> groups = [.. SyntheticGroups().Select(static group => group with { Routes = [] })];

        _ = Assert.Throws<InvalidDataException>(() => IcFrozenOracle.ValidateInventory(groups, IcRuleRouteComparisonFixture.LoadRoutes()));
    }

    /// <summary>Missing, added and malformed inventory or evidence always fails admission.</summary>
    [Theory]
    [InlineData("missing-route")]
    [InlineData("extra-route")]
    [InlineData("duplicate-route")]
    [InlineData("missing-selection")]
    [InlineData("extra-selection")]
    [InlineData("missing-digest")]
    [InlineData("missing-refusals")]
    [InlineData("missing-output")]
    [InlineData("unavailable-with-output")]
    public void InventoryMutationIsRefused(string mutation)
    {
        ImmutableArray<IcFrozenGroup> groups = BreakInventory(SyntheticGroups(), mutation);

        _ = Assert.Throws<InvalidDataException>(() => IcFrozenOracle.ValidateInventory(groups, IcRuleRouteComparisonFixture.LoadRoutes()));
    }

    /// <summary>Every persisted plan component participates in full equality.</summary>
    [Theory]
    [InlineData("fingerprint")]
    [InlineData("operations")]
    [InlineData("memory")]
    [InlineData("naming")]
    [InlineData("bindings")]
    [InlineData("commands")]
    [InlineData("validations")]
    [InlineData("refusals")]
    public void ChangedPlanComponentCannotCompareEqual(string component)
    {
        IcFrozenSelection original = SyntheticGroups()[0].Routes[0].Selections[0];
        IcFrozenSelection changed = ChangeSelection(original, component);

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => IcFrozenOracle.AssertSame(original, changed));
    }

    /// <summary>Unknown, duplicate and omitted JSON properties cannot silently acquire defaults.</summary>
    [Theory]
    [InlineData("unknown")]
    [InlineData("duplicate")]
    [InlineData("missing")]
    public void InvalidJsonShapeIsRefused(string mutation)
    {
        string text = IcFrozenOracle.Canonical(SyntheticGroups()[0]) + "\n";
        string changed = mutation switch
        {
            "unknown" => text.Replace("\"routes\":", "\"unknown\":true,\"routes\":", StringComparison.Ordinal),
            "duplicate" => text.Replace("\"group\":", "\"group\":\"duplicate\",\"group\":", StringComparison.Ordinal),
            "missing" => text.Replace(",\"schemaVersion\":1", string.Empty, StringComparison.Ordinal),
            _ => throw new ArgumentException("Unknown mutation.", nameof(mutation)),
        };

        _ = Assert.Throws<InvalidDataException>(() => IcFrozenOracle.Parse(changed));
    }

    /// <summary>Base-typed requirements retain derived fields and detect their changed values.</summary>
    [Fact]
    public void DerivedContractFieldsParticipateInTheFrozenDigest()
    {
        SyntheticRequirement first = new SyntheticBoundedRequirement(8);
        SyntheticRequirement changed = new SyntheticBoundedRequirement(9);

        JsonElement frozen = IcContractStructuralComparer.FrozenContract(new SyntheticContract(first));

        Assert.Equal(8, frozen.GetProperty("requirement").GetProperty("maximum").GetInt32());
        Assert.NotEqual(IcFrozenOracle.Digest(frozen),
            IcFrozenOracle.Digest(IcContractStructuralComparer.FrozenContract(new SyntheticContract(changed))));
    }

    /// <summary>Output identity, length, input identity and availability all participate in equality.</summary>
    [Theory]
    [InlineData("hash")]
    [InlineData("length")]
    [InlineData("inputs")]
    [InlineData("availability")]
    public void ChangedOutputEvidenceCannotCompareEqual(string component)
    {
        string hash = IcFrozenOracle.Digest("synthetic-output");
        string changedHash = IcFrozenOracle.Digest("changed-output");
        IcFrozenOutput original = new(false, [new IcFrozenOutputCase("synthetic", hash, 8, hash)]);
        IcFrozenOutputCase item = original.Cases[0];
        IcFrozenOutput changed = component switch
        {
            "hash" => original with { Cases = original.Cases.SetItem(0, item with { Sha256 = changedHash }) },
            "length" => original with { Cases = original.Cases.SetItem(0, item with { Length = 9 }) },
            "inputs" => original with { Cases = original.Cases.SetItem(0, item with { InputDigest = changedHash }) },
            "availability" => new IcFrozenOutput(true, []),
            _ => throw new ArgumentException("Unknown component.", nameof(component)),
        };

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => IcFrozenOracle.AssertSame(original, changed));
    }

    private static ImmutableArray<IcFrozenGroup> SyntheticGroups()
    {
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        string hash = IcFrozenOracle.Digest("synthetic-unit-contract");
        JsonElement empty = IcFrozenOracle.Element(new { });
        return [.. inventory.GroupBy(static route => route.IcId).OrderBy(static group => group.Key, StringComparer.Ordinal)
            .Select(group => new IcFrozenGroup(IcFrozenOracle.SchemaName, 1, group.Key,
                [.. group.OrderBy(static route => route.RouteId, StringComparer.Ordinal).Select(route => new IcFrozenRoute(route.RouteId,
                    [.. route.Selections.OrderBy(IcFrozenOracle.SelectionId, StringComparer.Ordinal).Select(selection =>
                        new IcFrozenSelection(IcFrozenOracle.SelectionId(selection), hash, hash, hash, empty, empty, hash, hash,
                            [new IcFrozenRefusal("missing-input:synthetic", ["synthetic.refusal"])]))], new IcFrozenOutput(true, [])))]))];
    }

    private static ImmutableArray<IcFrozenGroup> BreakInventory(ImmutableArray<IcFrozenGroup> groups, string mutation)
    {
        IcFrozenGroup group = groups[0];
        IcFrozenRoute route = group.Routes[0];
        IcFrozenSelection selection = route.Selections[0];
        ImmutableArray<IcFrozenRoute> routes = mutation switch
        {
            "missing-route" => group.Routes.RemoveAt(0),
            "extra-route" => group.Routes.Add(route with { RouteId = "route-unlisted" }),
            "duplicate-route" => group.Routes.Add(route),
            "missing-selection" => group.Routes.SetItem(0, route with { Selections = route.Selections.RemoveAt(0) }),
            "extra-selection" => group.Routes.SetItem(0, route with { Selections = route.Selections.Add(selection with { SelectionId = "unlisted" }) }),
            "missing-digest" => group.Routes.SetItem(0, route with { Selections = route.Selections.SetItem(0, selection with { PlanFingerprint = string.Empty }) }),
            "missing-refusals" => group.Routes.SetItem(0, route with { Selections = route.Selections.SetItem(0, selection with { Refusals = [] }) }),
            "missing-output" => group.Routes.SetItem(0, route with { Output = new IcFrozenOutput(false, []) }),
            "unavailable-with-output" => group.Routes.SetItem(0, route with
            {
                Output = new IcFrozenOutput(true, [new IcFrozenOutputCase("synthetic", selection.PlanFingerprint, 1, selection.PlanFingerprint)]),
            }),
            _ => throw new ArgumentException("Unknown mutation.", nameof(mutation)),
        };
        return groups.SetItem(0, group with { Routes = routes });
    }

    private static IcFrozenSelection ChangeSelection(IcFrozenSelection original, string component)
    {
        string changed = IcFrozenOracle.Digest("changed-unit-contract");
        JsonElement changedObject = IcFrozenOracle.Element(new { Changed = true });
        return component switch
        {
            "fingerprint" => original with { PlanFingerprint = changed },
            "operations" => original with { OperationListDigest = changed },
            "memory" => original with { MemoryLayoutDigest = changed },
            "naming" => original with { Naming = changedObject },
            "bindings" => original with { ReportBindings = changedObject },
            "commands" => original with { PostbuildCommandDigest = changed },
            "validations" => original with { ValidationDigest = changed },
            "refusals" => original with { Refusals = [new IcFrozenRefusal("missing-input:synthetic", ["changed.refusal"])] },
            _ => throw new ArgumentException("Unknown component.", nameof(component)),
        };
    }

    // Test-only values demonstrate the structural projection's polymorphic
    // contract; they never become route expectations or firmware policy.
    private abstract record SyntheticRequirement(string Kind);
    private sealed record SyntheticBoundedRequirement(int Maximum) : SyntheticRequirement("bounded");
    private sealed record SyntheticContract(SyntheticRequirement Requirement);
}
