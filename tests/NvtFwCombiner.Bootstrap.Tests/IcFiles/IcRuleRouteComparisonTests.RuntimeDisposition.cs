// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares custom runtime mappings with the published selection's V2 compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Custom General mappings inherit only the unchanged published integrity disposition.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 3)]
    public void RuntimeGeneralMappingMatchesV2(long length, long target)
    {
        IcRuleCatalog catalog = products.Catalog;
        IcPublishedRoute row = catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        ExplicitMapping mapping = new("custom-runtime", 1, ExplicitMappingOperationKind.CopyRange, "source-1",
            new ByteRange(0, length), CompositionAddressSpaceIds.OutputImage, new ByteRange(target, length),
            OverlapPolicy.Reject, 1, "Custom runtime comparison");
        CompiledComposition expected = Assert.IsType<CompiledComposition>(
            CompileGeneralMergeProduct(row.Publication.Axes.IcId, 8, mapping).CompiledComposition);
        IcTreeSourceIdentity tree = products.DynamicSource.Capture.Capture!.Identity;
        IcRuleCompileRequest request = new([new IcResolvedInput("source-1", "source", 2)], [mapping], []);
        (IcCompiledRulePlan actual, IcPublishedPlanBinding _) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(IcPublishedPlanBinding.Admit(
                row, declaration, catalog, tree, new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, tree.TreeDigest, row.RouteId),
                request, ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length", IcFactValue.String("0x8")))).Value;

        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
        Assert.Empty(NeutralPlanComparison.CompareValidations(expected.V2Details.Provenance.ValidationRequirements, actual.Validations));
        Assert.Empty(NeutralPlanComparison.CompareNaming(expected.V2Details.OutputNamingRequirement.FileNameTemplate,
            expected.V2Details.OutputNamingRequirement.AllowOverride, ExpandIc(row.Publication.Axes.IcId, actual.Naming), !actual.Naming.Locked));
    }
}
