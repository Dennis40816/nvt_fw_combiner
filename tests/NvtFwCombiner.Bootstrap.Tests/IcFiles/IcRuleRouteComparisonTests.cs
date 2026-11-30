// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares all IC selections with frozen V2 values without loading the legacy compiler.</summary>
public sealed class IcRuleRouteComparisonTests(ITestOutputHelper output)
{
    /// <summary>All 94 routes and 99 selections retain complete plan values and explicit projection blockers.</summary>
    [Fact]
    public void EveryCanonicalRouteHasAnExplicitComparisonOrBlocker()
    {
        JsonElement oracle = IcFrozenV2Oracle.Read();
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        Dictionary<string, IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes()
            .ToDictionary(static route => route.RouteId, StringComparer.Ordinal);
        JsonElement[] rows = [.. oracle.GetProperty("Selections").EnumerateArray()];
        Assert.Equal(94, inventory.Count);
        Assert.Equal(99, rows.Length);
        Assert.Equal(inventory.Keys.Order(StringComparer.Ordinal),
            rows.Select(static row => row.GetProperty("RouteId").GetString()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.All(rows, row => CompareSelection(catalog, inventory[Text(row, "RouteId")], row));
    }

    private void CompareSelection(IcRuleCatalog catalog, IcRuleInventoryRoute route, JsonElement row)
    {
        IcRuleInventorySelection seed = Assert.Single(route.Selections, seed => seed.Binding == Text(row, "Binding") &&
            seed.Layout == Text(row, "Layout") && seed.Plan == Text(row, "Plan"));
        Assert.Equal(row.GetProperty("SelectionFacts").GetRawText(), IcContractStructuralComparer.Freeze(seed.Facts).GetRawText());
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, seed.Binding, seed.Facts)).Value;
        JsonElement preparation = row.GetProperty("InputPreparation");
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcFrozenV2RequestReader.Compile(catalog, selection, preparation)).Value;
        JsonElement expected = row.GetProperty("Expected");
        Assert.Equal(expected.GetProperty("Plan").GetRawText(), PlanValue(compiled.Plan).GetRawText());
        Assert.Equal(expected.GetProperty("ValidationRequirements").GetRawText(), IcContractStructuralComparer.Freeze(
            NeutralPlanComparison.ProjectValidations(compiled.Validations, "validations")).GetRawText());
        Dictionary<string, ImmutableArray<NeutralValue>> bankValidations = compiled.BankValidations.ToDictionary(
            static pair => pair.Key, static pair => NeutralPlanComparison.ProjectValidations(pair.Value, "bankValidations." + pair.Key), StringComparer.Ordinal);
        Assert.Equal(expected.GetProperty("BankValidations").GetRawText(), IcContractStructuralComparer.Freeze(bankValidations).GetRawText());
        IcRuleCompileRequest request = IcFrozenV2RequestReader.Request(preparation.TryGetProperty("BaseRequest", out JsonElement baseRequest)
            ? baseRequest : preparation);
        IcProjectionIdentityMap identities = new(selection.Ic.IdentityAliases);
        IcContractProjection projection = identities.Translate(IcContractProjector.Project(selection, compiled, request.Inputs));
        CompareProjection(expected, "InputContract", projection.InputContract);
        CompareProjection(expected, "RegionAccessContract", projection.RegionAccessContract);
        CompareProjection(expected, "Context", projection.Context);
        CompareProjection(expected, "MemoryGeometry", projection.MemoryGeometry);
        bool general = route.Workflow == ExperienceIds.GeneralMerge;
        if (!general)
        {
            CompareProjection(expected, "OutputNamingRequirement", projection.OutputNamingRequirement);
        }
        string[] missing = general
            ? ["OutputNamingRequirement.TokenRequirements[ic].SourceKind", "Provenance.Identity"] : ["Provenance.Identity"];
        Assert.Equal(missing, projection.MissingFacts.Select(static error => error.Subject).Order(StringComparer.Ordinal));
        output.WriteLine(route.RouteId + " | " + seed.Binding + " | frozen plan equal; projection blockers=" + string.Join(",", missing));
    }

    private static void CompareProjection<T>(JsonElement expected, string property, IcFileResult<T> actual)
    {
        T value = Assert.IsType<IcFileResult<T>.Success>(actual).Value;
        Assert.Equal(expected.GetProperty(property).GetRawText(), IcContractStructuralComparer.Freeze(value).GetRawText());
    }

    internal static JsonElement PlanValue(CompositionPlan plan)
    {
        return IcContractStructuralComparer.Freeze(new
        {
            plan.OutputSpaceId,
            plan.Initializations,
            AddressSpaces = plan.AddressSpaces.OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal).ToArray(),
            Operations = NeutralPlanComparison.Project(plan),
        });
    }

    private static string Text(JsonElement value, string property)
    {
        return value.GetProperty(property).GetString() ?? throw new InvalidDataException("Missing oracle selection text: " + property);
    }
}
