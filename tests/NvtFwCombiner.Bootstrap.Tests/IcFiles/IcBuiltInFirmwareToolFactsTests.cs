// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the real IC selector and range owner through the source's diagnostic projection.</summary>
public sealed class IcBuiltInFirmwareToolFactsTests(IcBuiltInFirmwareToolsFixture fixture)
    : IClassFixture<IcBuiltInFirmwareToolsFixture>
{
    /// <summary>Each concrete CtrlRAM selection is covered, including TP-core and full-image layouts.</summary>
    public static TheoryData<string, string, string> CtrlRamRows()
    {
        TheoryData<string, string, string> rows = [];
        foreach (IcRuleInventoryRoute route in CtrlRamRoutes())
        {
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                rows.Add(route.RouteId, selection.Binding, BankChoice(selection));
            }
        }
        Assert.Equal(60, rows.Count);
        return rows;
    }

    private static string BankChoice(IcRuleInventorySelection selection)
    {
        return selection.Facts.TryGetValue("setting.banks", out IcFactValue? banks) ? banks.Text : "none";
    }

    /// <summary>The source retains full declarations, ordering, conditions, blocks and every resolved authority range.</summary>
    [Theory]
    [MemberData(nameof(CtrlRamRows))]
    public void EverySelectedToolRetainsAllDeclaredFacts(string routeId, string binding, string banks)
    {
        IcRuleInventoryRoute route = Assert.Single(CtrlRamRoutes(), item => item.RouteId == routeId);
        IcRuleInventorySelection inventory = Assert.Single(route.Selections,
            item => item.Binding == binding && BankChoice(item) == banks);
        BuiltInFirmwareToolRequest request = new(route.IcId, binding, inventory.Facts);
        BuiltInFirmwareToolFacts actual = fixture.Ic.ReadToolFacts(request).Require();
        IcRuleSelection expected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, route.IcId, binding, inventory.Facts)).Value;

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual.Selection, "Selection"));
        IcExternalInvocation[] declarations = [.. expected.Plan.Pre.Concat(expected.Plan.Steps).Concat(expected.Plan.Post)
            .Where(step => step.Run is not null && IcRuleSelector.Matches(step.When, expected.Facts, step.Mark))
            .Select(step => fixture.Catalog.Invocations[step.Run!]).OfType<IcExternalInvocation>()];
        Assert.NotEmpty(declarations);
        Assert.Equal(declarations.Length, actual.Invocations.Length);
        Assert.All(actual.Invocations, item => AssertWholeInvocation(expected.Layout,
            Assert.Single(declarations, declaration => declaration.Id == item.Declaration.Id), item));
    }

    /// <summary>The older interval includes its lower edge and excludes the newer edge; no branch is guessed.</summary>
    [Theory]
    [InlineData("0.9.9", false)]
    [InlineData("1.0.0", true)]
    [InlineData("1.9.9", true)]
    [InlineData("2.0.0", false)]
    [InlineData("2.0.1", false)]
    public void VersionIntervalEdgesUseDeclaredWhen(string version, bool accepted)
    {
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareToolRequest request = original with
        {
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        };
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(request);

        Assert.Equal(accepted, result is BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Available);
        if (!accepted)
        {
            AssertSelectionRefused(result);
        }
    }

    /// <summary>The newer binding starts exactly at 2.0.0 and does not claim the older interval.</summary>
    [Theory]
    [InlineData("1.9.9", false)]
    [InlineData("2.0.0", true)]
    [InlineData("2.0.1", true)]
    [InlineData("255.255.255", true)]
    public void NewerVersionIntervalUsesItsOwnDeclaredBinding(string version, bool accepted)
    {
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(original with
        {
            BindingId = "nt51925-ctrlram-replace-fw200-runtime-single@nt51925-ctrlram-fw200-single-tp-work-192k",
            Facts = original.Facts.SetItem("fields.common-fw-version", IcFactValue.String(version)),
        });

        Assert.Equal(accepted, result is BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Available);
        if (!accepted)
        {
            AssertSelectionRefused(result);
        }
    }

    /// <summary>A count belonging to another branch cannot reuse the explicitly selected single-chip binding.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void ContradictoryBranchCountIsRefused(long count)
    {
        BuiltInFirmwareToolRequest original = SingleRequest();
        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = fixture.Ic.ReadToolFacts(original with
        {
            Facts = original.Facts.SetItem("ic-count", IcFactValue.Integer(count)),
        });

        AssertSelectionRefused(result);
    }

    /// <summary>Unreadable Common FW metadata remains missing instead of selecting an arbitrary interval.</summary>
    [Fact]
    public void MissingVersionFactIsRefused()
    {
        BuiltInFirmwareToolRequest original = SingleRequest();

        AssertSelectionRefused(fixture.Ic.ReadToolFacts(original with
        {
            Facts = original.Facts.Remove("fields.common-fw-version"),
        }));
    }

    /// <summary>A missing binding is a typed selector failure, never a V2 lookup.</summary>
    [Fact]
    public void UnknownBindingIsRefused()
    {
        AssertSelectionRefused(fixture.Ic.ReadToolFacts(SingleRequest() with { BindingId = "unknown" }));
    }

    private static BuiltInFirmwareToolRequest SingleRequest()
    {
        return new BuiltInFirmwareToolRequest("NT51925",
            "nt51925-ctrlram-replace-fw141-runtime-single@nt51925-ctrlram-fw141-single-tp-work-192k",
            ImmutableDictionary<string, IcFactValue>.Empty
                .Add("reference-base", IcFactValue.String("present"))
                .Add("ctrlram-source", IcFactValue.String("present"))
                .Add("reference-base.length", IcFactValue.Integer(196608))
                .Add("ic-count", IcFactValue.Integer(1))
                .Add("fields.common-fw-version", IcFactValue.String("1.0.0")));
    }

    private static ImmutableArray<IcRuleInventoryRoute> CtrlRamRoutes()
    {
        return [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
            route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal) &&
            !route.Workflow.Contains("AB Replace", StringComparison.Ordinal))];
    }

    private static void AssertSelectionRefused(BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
        Assert.NotNull(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.Empty(refusal.CompilationIssues);
        _ = Assert.Throws<InvalidDataException>(result.Require);
    }

    private static void AssertWholeInvocation(IcLayout layout, IcExternalInvocation expected, IcBuiltInInvocationFacts actual)
    {
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual.Declaration, "Declaration"));
        Assert.Equal(IcRuleRanges.Resolve(layout, expected.Stage), actual.Stage);
        Assert.Equal(expected.MayRead.Select(endpoint => IcRuleRanges.Resolve(layout, endpoint)), actual.MayRead);
        Assert.Equal(expected.MayWrite.Select(endpoint => IcRuleRanges.Resolve(layout, endpoint)), actual.MayWrite);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Commands.Select(static command => command.Parameters),
            actual.Commands.Select(static command => command.Parameters), "Command.Parameters"));
        Assert.Equal(expected.Commands.Select(static command => command.Id), actual.Commands.Select(static command => command.Id));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Commands.SelectMany(static command => command.Blocks),
            actual.Commands.SelectMany(static command => command.Blocks).Select(static block => block.Declaration), "Command.Blocks"));
        Assert.Equal(expected.Commands.SelectMany(static command => command.Blocks)
            .Select(block => block.From is null ? null : IcRuleRanges.Resolve(layout, block.From)),
            actual.Commands.SelectMany(static command => command.Blocks).Select(static block => block.From));
        Assert.Equal(expected.Commands.SelectMany(static command => command.Blocks)
            .Select(block => block.To is null ? null : IcRuleRanges.Resolve(layout, block.To)),
            actual.Commands.SelectMany(static command => command.Blocks).Select(static block => block.To));
        Assert.Equal(expected.Artifacts.Select(static artifact => (artifact.Id, artifact.Basename)),
            actual.Artifacts.Select(static artifact => (artifact.Id, artifact.Basename)));
        Assert.Equal(expected.Artifacts.Select(artifact => IcRuleRanges.Resolve(layout, artifact.From)),
            actual.Artifacts.Select(static artifact => artifact.From));
    }
}
