// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Absent optional inputs permit only their own disabled operation trace.</summary>
public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>The Normal DP trace remains valid when the declared optional DP input is absent.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbsentOptionalInputRetainsItsDisabledOperationTrace(string icId)
    {
        (IcPublishedRoute row, IcCatalogSelectionDeclaration declaration) = OptionalTraceDeclaration(icId);

        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, icId, declaration.BindingId, declaration.Facts)).Value;

        IcStep disabled = Assert.Single(selected.Plan.Steps, static step => step.Id == "copy-dp-ab-image");
        Assert.False(IcRuleSelector.Matches(disabled.When, selected.Facts, disabled.Mark));
        Assert.Contains(Assert.IsType<IcPublishedStaticTrace>(Assert.Single(row.Profiles).StaticTrace).Operations,
            static operation => operation.OperationId == "copy-dp-ab-image");
        Assert.All(selected.Plan.Steps.Where(step => IcRuleSelector.Matches(step.When, selected.Facts, step.Mark)),
            static step => Assert.NotNull(step.Sequence));
    }

    /// <summary>A genuinely foreign trace entry is still refused alongside an allowed disabled entry.</summary>
    [Theory]
    [InlineData("extra")]
    [InlineData("foreign")]
    public void AbsentOptionalInputCannotAdmitExtraTraceEntry(string mutation)
    {
        (IcPublishedRoute row, IcCatalogSelectionDeclaration declaration) = OptionalTraceDeclaration("NT51919");
        IcPublishedProfile profile = Assert.Single(row.Profiles);
        IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
        IcPublishedOperationTrace foreign = Assert.IsType<IcPublishedStaticTrace>(Assert.Single(
            fixture.Catalog.PublishedRoutes.First(route => route.RouteId == StandardIdentity().RouteId).Profiles).StaticTrace).Operations[0];
        Assert.DoesNotContain(trace.Operations, operation => operation.OperationId == foreign.OperationId);
        IcPublishedStaticTrace changedTrace = mutation == "extra" ? MutateTrace(trace, "operations", "extra")
            : trace with { Operations = trace.Operations.Add(foreign with { Sequence = int.MaxValue }) };
        IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = changedTrace }] };
        IcRuleCatalog catalog = fixture.Catalog with
        {
            PublishedRoutes = fixture.Catalog.PublishedRoutes.SetItem(fixture.Catalog.PublishedRoutes.IndexOf(row), changed),
        };

        IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.Select(
            catalog, "NT51919", declaration.BindingId, declaration.Facts)).Error;

        Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
        Assert.Equal("StaticTrace.Extra", error.Subject);
    }

    /// <summary>Required, undeclared, unused inputs and other conditions cannot excuse an unconsumed trace.</summary>
    [Theory]
    [InlineData("required")]
    [InlineData("undeclared")]
    [InlineData("unused")]
    [InlineData("other-condition")]
    [InlineData("present")]
    public void DisabledTraceRequiresDeclaredAbsentOptionalInput(string mutation)
    {
        IcCatalogSelectionDeclaration declaration = OptionalTraceDeclaration("NT51919").Declaration;
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, "NT51919", declaration.BindingId, declaration.Facts)).Value;
        IcStep step = Assert.Single(selected.Plan.Steps, static step => step.Id == "copy-dp-ab-image");
        IcInput input = selected.Layout.Inputs["dp-ab-input"];
        IcRuleSelection changed = mutation switch
        {
            "required" => selected with { Layout = selected.Layout with { Inputs = selected.Layout.Inputs.SetItem(input.Id, input with { Required = true }) } },
            "undeclared" => selected with { Layout = selected.Layout with { Inputs = selected.Layout.Inputs.Remove(input.Id) } },
            "unused" => selected with { Plan = selected.Plan with { UsesInputs = selected.Plan.UsesInputs.Remove(input.Id) } },
            "other-condition" => selected with
            {
                Plan = selected.Plan with
                {
                    Steps = selected.Plan.Steps.Replace(step,
                step with { When = new IcWhen([new WhenCondition<IcFactValue>.Present("unrelated-fact", step.Mark)]) })
                }
            },
            "present" => selected with
            {
                Facts = selected.Facts.SetItem(input.Id, IcFactValue.String("present")),
                Plan = selected.Plan with
                {
                    Steps = selected.Plan.Steps.Replace(step,
                    step with { When = new IcWhen([new WhenCondition<IcFactValue>.Absent(input.Id, step.Mark)]) })
                },
            },
            _ => throw new ArgumentException("Unknown trace mutation.", nameof(mutation)),
        };

        IcBindingException error = Assert.Throws<IcBindingException>(() =>
            IcPublishedRouteAdmission.ApplyStaticTrace(fixture.Catalog, "NT51919", changed, declaration.Facts));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal("StaticTrace.Extra", error.Error.Subject);
    }

    private (IcPublishedRoute Row, IcCatalogSelectionDeclaration Declaration) OptionalTraceDeclaration(string icId)
    {
        IcPublishedRoute row = fixture.Catalog.PublishedRoutes.First(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == ExperienceIds.AbMerge);
        return (row, Assert.Single(row.Publication.Selections, static declaration => !declaration.Facts.ContainsKey("dp-ab-input")));
    }
}
