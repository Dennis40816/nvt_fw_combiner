// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares request-owned fill bytes through the existing General Merge pipeline.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Exercises all declared routes with the default and two nonzero fill bytes.</summary>
    public static TheoryData<string, byte> GeneralMergeFillCases()
    {
        TheoryData<string, byte> cases = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes()
            .Where(static route => route.Workflow == ExperienceIds.GeneralMerge))
        {
            cases.Add(route.RouteId, 0x00);
            cases.Add(route.RouteId, 0xA5);
            cases.Add(route.RouteId, 0xFF);
        }
        Assert.Equal(30, cases.Count);
        return cases;
    }

    /// <summary>Both source entries preserve complete V2 contracts, compositions, plans and output bytes.</summary>
    [Theory]
    [MemberData(nameof(GeneralMergeFillCases))]
    public void GeneralMergeFillRetainsCompleteV2Results(string routeId, byte fillByte)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        CapabilityRouteIdentity identity = products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(route => route.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        Assert.Contains("setting.requested-fill-byte", row.RequestFacts);
        Assert.Equal(IcFactValue.Integer(0), declaration.Facts["setting.requested-fill-byte"]);
        GeneralMergeOutputInitializer initializer = new(8, fillByte);
        ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(2, 2));
        BuiltInGeneralMergeContractRequest contract = new(identity.IcId, initializer,
            [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]);
        V2BuiltInFirmwareSource v2 = new();
        Assert.Null(IcContractStructuralComparer.FirstDifference(v2.ReadGeneralMergeContracts(contract).Require(),
            products.DynamicSource.ReadGeneralMergeContracts(contract).Require(), "contracts"));
        CompiledComposition expected = Assert.IsType<CompiledComposition>(
            CompileGeneralMergeProduct(identity.IcId, initializer.Capacity, mapping, fillByte).CompiledComposition);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts
                .SetItem("setting.requested-output-length", IcFactValue.String("0x8"))
                .SetItem("setting.requested-fill-byte", IcFactValue.Integer(fillByte)))).Value;
        IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(products.Catalog, selection,
            new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)], [mapping], []));
        Assert.Equal("PASS", CompareCompiled(expected, selection, compiled, identity.IcId).Status);
        CompositionPlan plan = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(compiled).Value.Plan;
        CompositionExecutionInput inputs = new(new Dictionary<string, byte[]> { ["source-1"] = [0x12, 0x34] });
        CompositionExecutionResult left = CompositionEngine.Execute(expected.Plan, inputs);
        CompositionExecutionResult right = CompositionEngine.Execute(plan, inputs);
        Assert.Equal(CompositionExecutionStatus.Succeeded, left.Status);
        Assert.Equal(left.Status, right.Status);
        Assert.Null(IcContractStructuralComparer.FirstDifference(left.Issues, right.Issues, "execution.issues"));
        Assert.Equal(left.OutputBytes.ToArray(), right.OutputBytes.ToArray());
        Assert.Equal(IcRuleComparisonProducts.HashBytes(left.OutputBytes.Span), IcRuleComparisonProducts.HashBytes(right.OutputBytes.Span));
        V2LogicalOutputCompileRequest request = new(initializer,
            [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]);
        CompiledComposition actual = products.DynamicSource.CompileLogicalOutput(identity, declaration, request,
            specializeLogicalOutput: true).Require();

        List<PlanDifference> differences = [.. NeutralPlanComparison.Compare(expected.Plan, actual.Plan)];
        AddGeneralCompositionDifferences(expected, actual, differences);
        Assert.Empty(differences);
        Assert.NotEqual(expected.CompilationFingerprint, actual.CompilationFingerprint);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(expected.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
    }
}
