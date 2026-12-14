// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires released General Merge authoring and runtime results to match V2.</summary>
public sealed class IcGeneralMergeAuthoringTests(BuiltInFirmwareSourceFixture fixture)
    : IClassFixture<BuiltInFirmwareSourceFixture>
{
    /// <summary>Every V2-admitted member is exercised with its default initializer and a custom mapping draft.</summary>
    public static TheoryData<string, bool> DraftCases()
    {
        TheoryData<string, bool> cases = [];
        foreach (string icId in BuiltInV2RegistrationRegistry.GeneralMergeByIc.Keys)
        {
            cases.Add(icId, false);
            cases.Add(icId, true);
        }
        return cases;
    }

    /// <summary>IC authoring cannot acquire members absent from the V2 admission contract.</summary>
    [Fact]
    public void SelectedSourceAdmitsExactlyTheV2Members()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        Assert.Equal(BuiltInV2RegistrationRegistry.GeneralMergeByIc.Keys.Order(StringComparer.Ordinal),
            source.ReadGeneralMergeSavedRuleParents().Require().Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>The same draft retains the complete plan and output, with each fingerprint bound to its own source.</summary>
    [Theory]
    [MemberData(nameof(DraftCases))]
    public async Task DraftRetainsCompleteV2PlanAndOutput(string icId, bool custom)
    {
        ArgumentNullException.ThrowIfNull(icId);
        GeneralMergeOutputInitializer initializer = fixture.V2General.GetGeneralMergeDefaultOutputInitializer(icId);
        Assert.Equal(initializer, fixture.IcGeneral.GetGeneralMergeDefaultOutputInitializer(icId));
        GeneralMergeDraftState draft = Draft(custom ? new GeneralMergeOutputInitializer(32) : initializer, custom);
        Dictionary<string, long> lengths = draft.Mappings.Rows.ToDictionary(static row => row.MappingId, static _ => 8L);
        GeneralMergeAuthoringPlanResult expected = fixture.V2General.PlanGeneralMerge(icId, draft, lengths, null);
        GeneralMergeAuthoringPlanResult actual = fixture.IcGeneral.PlanGeneralMerge(icId, draft, lengths, null);

        Assert.Empty(expected.Issues);
        Assert.Null(IcContractStructuralComparer.FirstDifference(
            fixture.V2General.GetGeneralMergeAdmission(icId, draft),
            fixture.IcGeneral.GetGeneralMergeAdmission(icId, draft), "admission"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Admission, actual.Admission, "planning.admission"));
        GeneralMergeAuthoringPlan expectedPlan = Assert.IsType<GeneralMergeAuthoringPlan>(expected.Plan);
        CompiledComposition v2 = expectedPlan.Capability.CompiledComposition;
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.GeneralMerge, "not-applicable", "generic");
        IcCatalogSelectionDeclaration declaration = Assert.Single(source.Publication.FindDynamicPublication(identity)!.Value.Route.Publication.Selections);
        IcRuleSelection selection = source.Compilation.SelectDynamicDeclaration(identity, declaration,
            declaration.Facts.SetItem("setting.requested-output-length", IcFactValue.String(
                "0x" + draft.OutputInitializer.Capacity.ToString("X", CultureInfo.InvariantCulture))), out _).Require();
        (IReadOnlyList<ExplicitMapping> mappings, IReadOnlyList<AddressSpace> spaces, _) =
            BuiltInGeneralAuthoringPlanner.CreateGeneralMergeMappings(expected.Admission!);
        Assert.All(expectedPlan.MappingDraft.Rows, static row => Assert.Equal(GeneralMergeIds.OutputRegionId, row.TargetRegionId));
        Assert.All(mappings, static mapping => Assert.Null(mapping.TargetRegionId));
        Assert.Equal<int>(custom ? [100, 110] : [100], mappings.Select(static mapping => mapping.Sequence));
        Assert.Equal(draft.Mappings.Rows.Select(static row => (row.MappingId, row.SourceRange, row.TargetRange, row.Provenance)),
            mappings.Select(static mapping => (mapping.MappingId, mapping.SourceRange, mapping.TargetRange, mapping.Provenance)));
        Assert.All(spaces, static space => Assert.Equal(8L, space.Length));
        IcRuleCompileRequest request = new([.. spaces.Select(static space =>
            new IcResolvedInput(space.AddressSpaceId, "source", space.Length))], [.. mappings], []);
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(source.Catalog.Require(), selection, request)).Value;

        Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, compiled.Plan));
        Assert.Empty(NeutralPlanComparison.CompareValidations(v2.V2Details.Provenance.ValidationRequirements, compiled.Validations));
        CompiledOutputNamingRequirement naming = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            IcContractProjector.ProjectNaming(selection, compiled, icId)).Value;
        Assert.Null(IcContractStructuralComparer.FirstDifference(v2.V2Details.OutputNamingRequirement, naming, "naming"));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(v2.Plan), CompiledComposition.FingerprintRulePlan(compiled.Plan));
        Assert.Empty(actual.Issues);
        GeneralMergeAuthoringPlan actualPlan = Assert.IsType<GeneralMergeAuthoringPlan>(actual.Plan);
        Assert.Equal(draft.Mappings.Rows.Select(static row => row.MappingId),
            actualPlan.Capability.GeneralExecutionPlan!.InputBindings.Select(static binding => binding.BindingId));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expectedPlan.MappingDraft, actualPlan.MappingDraft, "mappingDraft"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expectedPlan.InputResources, actualPlan.InputResources, "inputResources"));
        CompiledComposition ic = actualPlan.Capability.CompiledComposition;
        Assert.Equal(fixture.V2.CreateCatalogBindings().Require().CreateDynamicRouteResolver()(identity).CapabilityFingerprint,
            v2.CapabilityFingerprint);
        Assert.Equal(source.ReadDynamicRoute(identity).Require().CapabilityFingerprint, ic.CapabilityFingerprint);
        Assert.Equal(v2.Eligibility, ic.Eligibility);
        // Verify source-specific publication pins above, then compare every other composition field and execute both plans.
        await IcRuleRouteComparisonTests.AssertReleasedCompositionAsync(
            CompiledComposition.CreateV2(v2.Plan, v2.V2Details), CompiledComposition.CreateV2(ic.Plan, ic.V2Details),
            GeneralMergeExecutionInput(spaces), null);
    }

    /// <summary>Runtime compilation preserves the full V2 plan, output bytes and mutation ranges for both draft shapes.</summary>
    [Theory]
    [MemberData(nameof(DraftCases))]
    public async Task SelectedSourceRetainsCompleteV2RuntimeResults(string icId, bool custom)
    {
        ArgumentNullException.ThrowIfNull(icId);
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request(icId) with
        {
            Initializer = new GeneralMergeOutputInitializer(custom ? 32 : 256),
        };
        await AssertGeneralMergeRuntimeMatchesV2Async(request);
    }

    /// <summary>Unsupported membership remains a typed source fact and the existing planner issue code.</summary>
    [Fact]
    public void UnpublishedMemberCannotUseAnotherSource()
    {
        GeneralMergeDraftState draft = Draft(new GeneralMergeOutputInitializer(32), false);
        GeneralMergeAuthoringPlanResult result = fixture.IcGeneral.PlanGeneralMerge("NT51925", draft,
            new Dictionary<string, long>(StringComparer.Ordinal) { ["first"] = 8 }, null);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            fixture.Ic.CompileLogicalOutput(BuiltInFirmwareSourceFixture.Request("NT51925"))).Refusal;

        Assert.Null(result.Plan);
        Assert.Equal(CompositionPlanningIssueCodes.GeneralMergeMemberNotAdmitted, Assert.Single(result.Issues).Code);
        GeneralMergeAuthoringPlanResult expected = fixture.V2General.PlanGeneralMerge("NT51925", draft,
            new Dictionary<string, long>(StringComparer.Ordinal) { ["first"] = 8 }, null);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, result, "planning"));
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("GeneralMerge.RoutePublication", refusal.Fact);
    }

    /// <summary>Mapping and resource refusals retain the full V2 admission and issue codes before runtime compilation.</summary>
    [Theory]
    [InlineData(1, 8, GeneralAuthoringIssueCodes.TargetOutOfBounds)]
    [InlineData(32, 1, GeneralAuthoringIssueCodes.SourceOutOfBounds)]
    [InlineData(32, 2147483648L, GeneralAuthoringIssueCodes.FileSizeExceeded)]
    public void InvalidMappingOrResourceRetainsV2Refusal(long capacity, long fileLength, string code)
    {
        GeneralMergeDraftState draft = Draft(new GeneralMergeOutputInitializer(capacity), false);
        Dictionary<string, long> lengths = new(StringComparer.Ordinal) { ["first"] = fileLength };
        GeneralMergeAuthoringPlanResult expected = fixture.V2General.PlanGeneralMerge("NT51950", draft, lengths, null);
        GeneralMergeAuthoringPlanResult actual = fixture.IcGeneral.PlanGeneralMerge("NT51950", draft, lengths, null);

        Assert.Null(expected.Plan);
        Assert.Null(actual.Plan);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Admission, actual.Admission, "admission"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Issues, actual.Issues, "issues"));
        Assert.Contains(actual.Issues, issue => issue.Code == code);
    }

    /// <summary>A requested nonzero fill retains the complete V2 plan, output bytes and mutation ranges.</summary>
    [Fact]
    public async Task RequestedFillRetainsCompleteV2RuntimeResults()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51950") with
        {
            Initializer = new GeneralMergeOutputInitializer(256, 255),
        };
        await AssertGeneralMergeRuntimeMatchesV2Async(request);
    }

    private async Task AssertGeneralMergeRuntimeMatchesV2Async(BuiltInGeneralMergeContractRequest request)
    {
        CompiledComposition expected = fixture.V2.CompileLogicalOutput(request).Require();
        CompiledComposition actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(
            fixture.Ic.CompileLogicalOutput(request)).Value;
        await IcRuleRouteComparisonTests.AssertReleasedCompositionAsync(expected, actual, GeneralMergeExecutionInput(request.Sources), null);
    }

    private static CompositionExecutionInput GeneralMergeExecutionInput(IEnumerable<AddressSpace> spaces)
    {
        return new CompositionExecutionInput(spaces.ToDictionary(static space => space.AddressSpaceId,
            static space => new byte[checked((int)space.Length)], StringComparer.Ordinal));
    }

    private static GeneralMergeDraftState Draft(GeneralMergeOutputInitializer initializer, bool custom)
    {
        GeneralMappingDraftRow first = Row("first", custom ? 1 : 0, custom ? 8 : 0, 4);
        return new GeneralMergeDraftState(initializer, new GeneralMappingDraftState(
            custom ? [first, Row("second", 2, 16, 3)] : [first]));
    }

    private static GeneralMappingDraftRow Row(string id, long sourceStart, long targetStart, long length)
    {
        return new GeneralMappingDraftRow(id, ExplicitMappingOperationKind.CopyRange,
            GeneralMappingSource.File("source.bin"), new ByteRange(sourceStart, length),
            CompositionAddressSpaceIds.OutputImage, new ByteRange(targetStart, length), OverlapPolicy.Reject,
            1, "Synthetic General Merge source parity", targetRegionId: GeneralMergeIds.OutputRegionId);
    }
}
