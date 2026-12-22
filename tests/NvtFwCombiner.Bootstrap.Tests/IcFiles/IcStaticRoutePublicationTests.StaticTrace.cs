// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Static trace admission rejects missing, mismatched and unconsumed declared identities.</summary>
public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>Every declared trace row must bind exactly one active operation or validation.</summary>
    [Theory]
    [InlineData("operations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("operations", "wrong", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("operations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData("validations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Validations")]
    [InlineData("validations", "wrong", (int)IcFileErrorCode.MissingFact, "StaticTrace.Validations")]
    [InlineData("validations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    public void StaticTraceRequiresExactActiveMembership(string field, string mutation, int code, string subject)
    {
        IcPublishedRoute row = fixture.Catalog.PublishedRoutes.First(route => route.RouteId == StandardIdentity().RouteId);
        IcPublishedProfile profile = Assert.Single(row.Profiles);
        IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
        IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = MutateTrace(trace, field, mutation) }] };
        IcRuleCatalog catalog = fixture.Catalog with
        {
            PublishedRoutes = fixture.Catalog.PublishedRoutes.SetItem(fixture.Catalog.PublishedRoutes.IndexOf(row), changed),
        };
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];

        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(catalog, row.Publication.Axes.IcId,
            declaration.BindingId, declaration.Facts);

        IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(result).Error;
        Assert.Equal((IcFileErrorCode)code, error.Code);
        Assert.Equal(subject, error.Subject);
    }

    /// <summary>Another authored option keeps its original plan and cannot borrow the published route trace.</summary>
    [Fact]
    public void NonPublishedOptionDoesNotBorrowStaticTrace()
    {
        IcPublishedRoute row = fixture.Catalog.PublishedRoutes.First(route => route.RouteId == StandardIdentity().RouteId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("setting.vendor-footer", IcFactValue.Boolean(true));

        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, row.Publication.Axes.IcId, declaration.BindingId, facts)).Value;

        Assert.Same(fixture.Catalog.Rules[selected.Binding.RuleId].Plans[declaration.PlanId], selected.Plan);
    }

    private static IcPublishedStaticTrace MutateTrace(IcPublishedStaticTrace trace, string field, string mutation)
    {
        if (field == "operations")
        {
            IcPublishedOperationTrace first = trace.Operations[0];
            ImmutableArray<IcPublishedOperationTrace> operations = mutation switch
            {
                "missing" => trace.Operations.RemoveAt(0),
                "wrong" => trace.Operations.SetItem(0, first with { OperationId = "undeclared-operation" }),
                "extra" => trace.Operations.Add(first with { OperationId = "extra-operation", Sequence = int.MaxValue }),
                _ => throw new ArgumentException("Unknown trace mutation.", nameof(mutation)),
            };
            return trace with { Operations = operations };
        }
        IcPublishedValidationTrace validation = trace.Validations[0];
        ImmutableArray<IcPublishedValidationTrace> validations = mutation switch
        {
            "missing" => trace.Validations.RemoveAt(0),
            "wrong" => trace.Validations.SetItem(0, validation with { IssueCode = "UNDECLARED_ISSUE" }),
            "extra" => trace.Validations.Add(validation with { RuleId = "extra-validation", IssueCode = "EXTRA_ISSUE" }),
            _ => throw new ArgumentException("Unknown trace mutation.", nameof(mutation)),
        };
        return trace with { Validations = validations };
    }
}
