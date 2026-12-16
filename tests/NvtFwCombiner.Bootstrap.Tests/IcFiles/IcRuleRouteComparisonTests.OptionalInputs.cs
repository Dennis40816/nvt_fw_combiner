// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects fixed optional-input state and exact publication fingerprints.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets all seven AB Merge Dummy DP and optional LDC states.</summary>
    public static TheoryData<string, int> OptionalInputSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, int> rows = [];
        foreach (IcPublishedRoute row in catalog.PublishedRoutes)
        {
            for (int index = 0; index < row.Publication.Selections.Length; index++)
            {
                IcCatalogSelectionDeclaration selection = row.Publication.Selections[index];
                if (row.Publication.Axes.WorkflowId == ExperienceIds.AbMerge && !selection.Facts.ContainsKey("dp-ab-input"))
                {
                    rows.Add(row.RouteId, index);
                }
            }
        }
        Assert.Equal(7, rows.Count);
        return rows;
    }
    /// <summary>Runs optional-input admission through the shared fixture.</summary>
    public sealed partial class Group05
    {
        /// <summary>Every optional-input state refuses an empty pin and the different present-input pin.</summary>
        [Theory]
        [MemberData(nameof(OptionalInputSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void OptionalInputPlanCannotBorrowPresentPinOrUseEmptyPin(string routeId, int selectionIndex)
        {
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[selectionIndex];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            IcRuleCompileRequest request = AbEnvelopeRequest(Comparison.Products.Catalog, selection, checked((int)selection.Layout.Size.Length!.Value));
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, request)).Value;
            IcCatalogSelectionDeclaration empty = declaration with { V2PlanFingerprint = string.Empty };
            IcPublishedRoute emptyRow = row with { Publication = row.Publication with { Selections = [empty] } };
            IcCatalogSelectionDeclaration wrong = declaration with
            {
                V2PlanFingerprint = row.Publication.Selections.First(present => present.BindingId == declaration.BindingId &&
                    present.Facts.ContainsKey("dp-ab-input") &&
                    present.Facts.ContainsKey("ldc-input") == declaration.Facts.ContainsKey("ldc-input")).V2PlanFingerprint,
            };
            IcPublishedRoute wrongRow = row with { Publication = row.Publication with { Selections = [wrong] } };

            IcPublishedPlanAdmission emptyAdmission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(emptyRow, empty, Comparison.Products.Catalog, selection, request)).Value.Admission;
            IcPublishedPlanAdmission wrongAdmission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(wrongRow, wrong, Comparison.Products.Catalog, selection, request)).Value.Admission;

            Assert.Null(emptyAdmission.Binding);
            Assert.Null(wrongAdmission.Binding);
            Assert.Equal(IcPublishedPlanRefusalKind.MissingFingerprint, Assert.IsType<IcPublishedPlanRefusal>(emptyAdmission.Refusal).Kind);
            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, Assert.IsType<IcPublishedPlanRefusal>(wrongAdmission.Refusal).Kind);
            Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan), Assert.IsType<IcPublishedPlanRefusal>(wrongAdmission.Refusal).Actual);
        }
    }
}
