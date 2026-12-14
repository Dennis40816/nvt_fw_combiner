// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves declared facts cannot change without failing the complete product comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Each declaration category is mutated independently of the product compiler.</summary>
        [Theory]
        [InlineData("role")]
        [InlineData("extension")]
        [InlineData("access")]
        [InlineData("reason")]
        [InlineData("allowed-regions")]
        [InlineData("view-id")]
        [InlineData("view-range")]
        public void ChangedViewContractFactFailsProductComparison(string fact)
        {
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            IcRuleInventoryRoute route = IcRuleRouteComparisonFixture.LoadRoutes().First(static route =>
                route.IcId == "NT51917" && route.Workflow == ExperienceIds.StandardMerge);
            IcRuleInventorySelection inventory = route.Selections[0];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
            CapabilityRouteIdentity identity = BuiltInCanonicalCapabilityPolicy.Load().Routes.First(candidate =>
                candidate.Identity.RouteId == route.RouteId).Identity;
            CompiledComposition existing = Comparison.CompileSelectedStandard(identity, selection);
            IcRuleCompileRequest request = new([.. existing.Plan.AddressSpaces
                .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(catalog, selection, request)).Value;

            IcContractProjectionComparisonResult result = CompareContractProjection(existing, MutateFact(selection, fact), compiled, request.Inputs);

            Assert.NotEmpty(result.Differences);
        }

        /// <summary>Physical bank metadata is compared even when the operations and bytes do not change.</summary>
        [Fact]
        public void ChangedBankAlignmentFailsMemoryGeometryComparison()
        {
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            IcRuleInventoryRoute route = IcRuleRouteComparisonFixture.LoadRoutes().First(static route =>
                route.IcId == "NT51929" && route.Workflow.StartsWith(ExperienceIds.AbMerge, StringComparison.Ordinal));
            IcRuleInventorySelection inventory = route.Selections[0];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
            FirmwareMapGeometry geometry = Assert.IsType<FirmwareMapGeometry>(selection.Layout.Geometry);
            Assert.Same(geometry, Assert.IsType<IcFileResult<FirmwareMapGeometry?>.Success>(
                IcContractProjector.ProjectMemory(selection)).Value);
            Assert.Same(geometry, new IcProjectionIdentityMap([]).Memory(geometry));
            IcRegion root = selection.Layout.PhysicalRegions.First(static region => region.Parent is null);
            selection = selection with
            {
                Layout = selection.Layout with
                {
                    PhysicalRegions = selection.Layout.PhysicalRegions.Replace(root, root with { Alignment = 2 }),
                },
            };
            CapabilityRouteIdentity identity = BuiltInCanonicalCapabilityPolicy.Load().Routes.First(candidate =>
                candidate.Identity.RouteId == route.RouteId).Identity;

            IcRuleRouteComparisonResult result = Comparison.CompareAbMerge(catalog, identity, selection);

            IcContractProjectionComparisonResult projection = Assert.IsType<IcContractProjectionComparisonResult>(result.Projection);
            Assert.Contains(projection.Differences, static difference => difference.Path.StartsWith("MemoryGeometry.", StringComparison.Ordinal));
        }

        /// <summary>All canonical read views, including empty views, preserve their complete declared facts.</summary>
        [Fact]
        public void EveryReadViewMatchesItsProductOwner()
        {
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            Dictionary<string, IcReadView> expected = ProductReadViews();
            Dictionary<string, IcReadView> actual = catalog.Ics.Values.SelectMany(static ic =>
                    ic.ReadViews.Values.Select(new IcProjectionIdentityMap(ic.IdentityAliases).ReadView))
                .ToDictionary(static view => view.Id, StringComparer.Ordinal);

            Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "ReadViews"));
        }

        /// <summary>Changing full-image identity, read access or the deliberate empty metadata outcome fails comparison.</summary>
        [Theory]
        [InlineData("identity")]
        [InlineData("access")]
        [InlineData("metadata")]
        public void ChangedReadViewFactFailsProductComparison(string fact)
        {
            IcReadView actual = IcRuleRouteComparisonFixture.LoadCatalog().Ics["ic/nt51928.yaml"].ReadViews[
                "nt51928-standard-merge-256k-full-image-metadata"];
            IcReadView expected = ProductReadViews()[actual.Id];
            IcReadView changed = fact switch
            {
                "identity" => actual with { Id = "changed-view" },
                "access" => actual with { Access = RegionAccessKind.Whole },
                "metadata" => actual with { MetadataBindings = [new IcReadMetadataBinding("unexpected", "unexpected", [], [])] },
                _ => throw new ArgumentOutOfRangeException(nameof(fact)),
            };

            PlanDifference? difference = IcContractStructuralComparer.FirstDifference(expected, changed, "ReadView");

            Assert.NotNull(difference);
        }
    }

    private static IcRuleSelection MutateFact(IcRuleSelection selection, string fact)
    {
        IcViewContract contract = Assert.IsType<IcViewContract>(selection.Contract);
        CompositionInputSlotDefinition input = contract.Inputs[0];
        IcAccessRequirement access = contract.Access[0];
        IcPhysicalView view = contract.Views[0];
        IcViewContract changed = fact switch
        {
            "role" => contract with { Inputs = contract.Inputs.Replace(input, ChangedInput(input, "changed-role", input.AcceptedExtensions)) },
            "extension" => contract with { Inputs = contract.Inputs.Replace(input, ChangedInput(input, input.Role, [".img"])) },
            "access" => contract with { Access = contract.Access.Replace(access, access with { Access = RegionAccessKind.ReadOnly }) },
            "reason" => contract with { Access = contract.Access.Replace(access, access with { Reason = "Changed reason." }) },
            "allowed-regions" => contract with { Access = contract.Access.Replace(access, access with { RegionId = "flash-image", Access = RegionAccessKind.Parts, AllowedRegions = ["tp-code"] }) },
            "view-id" => contract with { Views = contract.Views.Replace(view, view with { Id = "changed-view" }) },
            "view-range" => contract with { Views = contract.Views.Replace(view, view with { Range = new IcEndpoint.Region(view.Space, "tp-code", 1, 1, selection.Plan.Mark) }) },
            _ => throw new ArgumentOutOfRangeException(nameof(fact)),
        };
        return selection with { Contract = changed };
    }

    private static CompositionInputSlotDefinition ChangedInput(
        CompositionInputSlotDefinition input, string role, IReadOnlyList<string> extensions)
    {
        return new CompositionInputSlotDefinition(input.SlotId, role, input.ArtifactClass, input.Required,
            input.Cardinality, extensions, input.LengthRequirement, input.Normalization, input.NotApplicableReason);
    }

    private static Dictionary<string, IcReadView> ProductReadViews()
    {
        Dictionary<string, IcReadView> views = CanonicalFullImageMetadataInventory.Create().Select(static plan => plan.FullImageContext)
            .OfType<CanonicalFullImageMetadataContext>().Select(static context => context.View).DistinctBy(static view => view.ViewId)
            .ToDictionary(static view => view.ViewId, static view => new IcReadView(view.ViewId, view.ImageMap.MapId,
                RegionAccessKind.ReadOnly, [.. view.MemberIds], [.. view.MetadataBindings.Select(static binding =>
                    new IcReadMetadataBinding(binding.BindingId, binding.Structure.StructureId, [.. binding.TargetReferences], [.. binding.EvidenceRefs]))],
                [.. view.EvidenceRefs]), StringComparer.Ordinal);
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.StandardMergeByIc["NT51925"];
        Assert.Empty(registration.GetFirmwareFamily().FullImageMetadataViews ?? []);
        IReadOnlyList<FirmwareImageMap> maps = registration.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        foreach (FirmwareImageMap map in maps.Where(static map => map.Applicability.CommonFirmwareVersionFrom is not null))
        {
            views.Add(map.MapId, new IcReadView(map.MapId, map.MapId, RegionAccessKind.ReadOnly,
                [.. map.Applicability.MemberIds], [], [.. map.EvidenceRefs]));
        }
        return views;
    }
}
