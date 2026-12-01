// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Uses independent persisted values as the expected side of both compiler paths.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>V2 may not silently change the reference contract used by the migration.</summary>
    [Fact]
    public void V2PlansMatchFrozenOracle()
    {
        AssertFrozenSelections(useIcFiles: false);
    }

    /// <summary>The IC-file path compares with frozen data instead of a live V2 expected result.</summary>
    [Fact]
    public void IcFilePlansMatchFrozenOracle()
    {
        AssertFrozenSelections(useIcFiles: true);
    }

    private void AssertFrozenSelections(bool useIcFiles)
    {
        ImmutableArray<IcFrozenGroup> frozen = IcFrozenOracle.Read();
        ImmutableDictionary<string, ImmutableArray<IcFrozenSelection>> actual = CaptureFrozenSelections(useIcFiles);
        foreach (IcFrozenRoute route in frozen.SelectMany(static group => group.Routes))
        {
            output.WriteLine(route.RouteId);
            IcFrozenOracle.AssertSame(route.Selections, actual[route.RouteId]);
        }
    }

    internal ImmutableDictionary<string, ImmutableArray<IcFrozenSelection>> CaptureFrozenSelections(bool useIcFiles)
    {
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        Dictionary<string, CapabilityRouteIdentity> identities = products.Policy.Routes.ToDictionary(
            static route => route.Identity.RouteId, static route => route.Identity, StringComparer.Ordinal);
        Assert.Equal(94, identities.Count);
        Assert.Equal(identities.Keys.Order(StringComparer.Ordinal), inventory.Select(static route => route.RouteId).Order(StringComparer.Ordinal));
        IcCatalogBaselineFixture baseline = new();
        Dictionary<string, MetadataPlanReportProjection[]> reportBindings = baseline.Baseline.Routes.ToDictionary(
            static route => route.Identity.RouteId, ProductReportBindings, StringComparer.Ordinal);
        ImmutableDictionary<string, ImmutableArray<IcFrozenSelection>>.Builder routes =
            ImmutableDictionary.CreateBuilder<string, ImmutableArray<IcFrozenSelection>>(StringComparer.Ordinal);
        foreach (IcRuleInventoryRoute route in inventory.OrderBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            ImmutableArray<IcFrozenSelection>.Builder selections = ImmutableArray.CreateBuilder<IcFrozenSelection>();
            foreach (IcRuleInventorySelection selection in route.Selections.OrderBy(IcFrozenOracle.SelectionId, StringComparer.Ordinal))
            {
                IcRuleRouteComparisonResult result = CompareSelection(products.Catalog, identities[route.RouteId], route, selection);
                Assert.True(result.Compared, route.RouteId + ": " + result.Detail);
                IcContractProjectionComparisonResult contracts = Assert.IsType<IcContractProjectionComparisonResult>(result.Projection);
                IcNamingConsumerCase pair = Assert.IsType<IcNamingConsumerCase>(contracts.NamingConsumer);
                selections.Add(useIcFiles
                    ? FreezeIcSelection(selection, pair, contracts.ResolvedInputs)
                    : FreezeProductSelection(selection, pair.Product, reportBindings[route.RouteId]));
            }
            routes.Add(route.RouteId, selections.ToImmutable());
        }
        Assert.Equal(99, routes.Values.Sum(static selections => selections.Length));
        return routes.ToImmutable();
    }

    private static IcFrozenSelection FreezeProductSelection(
        IcRuleInventorySelection selection, CompiledComposition product, MetadataPlanReportProjection[] reports)
    {
        JsonElement naming = IcFrozenOracle.Element(IcNamingContractComparison.ProductFacts(product.V2Details.OutputNamingRequirement));
        // Freeze semantic bindings, not the old bundle's custody identity. ADR 0088
        // deliberately changes custody; the input, region and context facts stay.
        JsonElement reportBindings = IcFrozenOracle.Element(new
        {
            InputContract = IcContractStructuralComparer.FrozenContract(product.V2Details.InputContract),
            RegionAccessContract = IcContractStructuralComparer.FrozenContract(product.V2Details.RegionAccessContract),
            Context = IcContractStructuralComparer.FrozenContract(product.V2Details.Provenance.Context.ContractFacts),
            MetadataReports = reports,
        });
        return NeutralPlanComparison.Freeze(IcFrozenOracle.SelectionId(selection), product.Plan,
            (product.V2Details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.ImageMap.Geometry,
            naming, reportBindings, product.V2Details.Provenance.ValidationRequirements);
    }

    private static IcFrozenSelection FreezeIcSelection(
        IcRuleInventorySelection selection, IcNamingConsumerCase pair, ImmutableArray<IcResolvedInput> inputs)
    {
        IcProjectionIdentityMap identities = new(pair.Selection.Ic.IdentityAliases);
        IcContractProjection projection = identities.Translate(IcContractProjector.Project(pair.Selection, pair.Compiled, inputs));
        CompiledInputContract inputContract = RequireFrozenProjection(projection.InputContract);
        JsonElement naming = IcFrozenOracle.Element(IcNamingContractComparison.DeclarationFacts(pair.Selection, identities));
        JsonElement reportBindings = IcFrozenOracle.Element(new
        {
            InputContract = IcContractStructuralComparer.FrozenContract(inputContract),
            RegionAccessContract = IcContractStructuralComparer.FrozenContract(RequireFrozenProjection(projection.RegionAccessContract)),
            Context = IcContractStructuralComparer.FrozenContract(RequireFrozenProjection(projection.Context)),
            MetadataReports = IcReportBindings(pair.Selection, inputContract, identities),
        });
        return NeutralPlanComparison.Freeze(IcFrozenOracle.SelectionId(selection), pair.Compiled.Plan,
            RequireFrozenProjection(projection.MemoryGeometry), naming, reportBindings, pair.Compiled.Validations);
    }

    private static T RequireFrozenProjection<T>(IcFileResult<T> result)
    {
        return result is IcFileResult<T>.Success success ? success.Value
            : throw new InvalidDataException("Frozen comparison cannot admit a missing IC contract: " +
                ((IcFileResult<T>.Failure)result).Error.Code + ":" + ((IcFileResult<T>.Failure)result).Error.Subject);
    }

    internal static MetadataPlanReportProjection[] ProductReportBindings(IcCatalogProductRoute route)
    {
        return [.. route.ReportMetadata.SelectMany(static plan => plan.ReportProjections).Distinct()
            .OrderBy(static binding => binding.SpaceId, StringComparer.Ordinal).ThenBy(static binding => binding.SlotId, StringComparer.Ordinal)];
    }

    private static MetadataPlanReportProjection[] IcReportBindings(
        IcRuleSelection selection, CompiledInputContract inputs, IcProjectionIdentityMap identities)
    {
        // MetadataPlanDefinition owns report classification. Translate only its
        // explicitly declared IC counterpart through the admitted input contract.
        IcMetadataProjection metadata = IcMetadataProjector.Project(selection.Layout);
        List<MetadataPlanReportProjection> reports = [];
        foreach (IcMetadataBindingProjection declaration in metadata.Bindings.Where(static binding =>
            binding.Uses.Contains("report-classification", StringComparer.Ordinal)))
        {
            string space = identities.Identity(declaration.Input);
            CompiledInputSpaceBinding[] matches = [.. inputs.SpaceBindings.Where(binding => binding.AddressSpaceId == space)];
            if (matches is not [CompiledInputSpaceBinding input])
            {
                throw new InvalidDataException("MissingFact: ReportBindings has no unique admitted input for " + space);
            }
            reports.Add(new MetadataPlanReportProjection(space, input.SlotId));
        }
        return [.. reports.Distinct().OrderBy(static binding => binding.SpaceId, StringComparer.Ordinal)
            .ThenBy(static binding => binding.SlotId, StringComparer.Ordinal)];
    }
}
