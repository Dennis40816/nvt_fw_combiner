// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards current IC publication, selection and policy admission.</summary>
public sealed partial class IcCatalogCompatibilityTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>Projection retains full selected declarations, including every layout, rule, option, input and document identity.</summary>
    [Fact]
    public void EverySelectedDeclarationIsProjectedAsFullValues()
    {
        IcCatalogProjection projection = Project();

        Assert.All(projection.Routes, route => Assert.All(route.Selections, selection =>
        {
            IcCatalogSelectionDeclaration declaration = fixture.Publications.First(publication => publication.Axes == route.Axes)
                .Selections.First(item => IcRuleRouteComparisonFixture.MatchesSelection(item,
                    selection.Identity.BindingId, selection.Identity.LayoutId, selection.Identity.PlanId, selection.SelectionFacts));
            IcRuleSelection expected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                fixture.Catalog, route.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
            Assert.Equivalent(expected.Layout, selection.Layout, strict: true);
            Assert.Equivalent(expected.Binding, selection.Binding, strict: true);
            Assert.Equal(fixture.Catalog.Rules[expected.Binding.RuleId].IcRefs, selection.RuleIcRefs);
            Assert.Equivalent(expected.Plan, selection.Plan, strict: true);
            Assert.Equivalent(expected.Naming, selection.Naming, strict: true);
            // The one selection that shares a plan with an LDC selection while it forbids the LDC input.
            IEnumerable<string> listed = selection.Identity.BindingId == "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay"
                ? expected.Plan.UsesInputs.Where(static id => id != "ldc-input")
                : expected.Plan.UsesInputs;
            Assert.Equal(listed, selection.Inputs.Select(static input => input.Id));
            Assert.Equal(expected.Ic.SourcePath, selection.Identity.Document.SourcePath);
            Assert.Equal(expected.Ic.IcIds.Order(StringComparer.Ordinal), selection.Identity.Document.IcIds);
            Assert.Equal(expected.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal),
                selection.SelectionFacts.OrderBy(static pair => pair.Key, StringComparer.Ordinal));
            Assert.All(selection.Options, option =>
            {
                IcSetting expectedOption = (option.Scope == IcCatalogOptionScope.Setting ? expected.Plan.Settings : expected.Plan.OptionDefaults)
                    .First(setting => setting.Id == option.Id);
                Assert.Equal(expectedOption.Default, option.Default);
                Assert.Equal(expectedOption.Type, option.Type);
                Assert.Equal(expectedOption.Values, option.Values);
                Assert.Equal(expectedOption.MinimumLength, option.MinimumLength);
                Assert.Equal(expectedOption.MaximumLength, option.MaximumLength);
            });
            Assert.Equal(expected.Plan.Settings.Length + expected.Plan.OptionDefaults.Length, selection.Options.Length);
        }));
    }

    private IcCatalogProjection Project()
    {
        IcCatalogProjectionResult result = IcCatalogProjector.Project(fixture.Catalog, fixture.Publications);
        Assert.True(result.Succeeded, string.Join(", ", result.Issues));
        return Assert.IsType<IcCatalogProjection>(result.Projection);
    }
}
