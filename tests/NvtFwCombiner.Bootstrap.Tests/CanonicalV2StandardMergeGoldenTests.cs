using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Owner-approved Golden evidence for IC Standard Merge families.</summary>
public sealed class CanonicalV2StandardMergeGoldenTests
{
    /// <summary>Two direct NT51929 cases cannot be selected without an explicit case id.</summary>
    [Fact]
    public void StandardMergeReaderRequiresCaseIdForNt51929WithTwoDirectCases()
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
            V2StandardMergeGoldenTestSupport.ReadGoldenCase("51929"));

        Assert.Equal("Canonical IC '51929' requires a case id.", error.Message);
    }

    /// <summary>The V2 reader resolves the fingerprint case by the pair. The footer case is read only by the footer host test.</summary>
    [Theory]
    [InlineData("nt51929-gen-flash")]
    public void StandardMergeReaderSelectsExplicitNt51929Case(string caseId)
    {
        System.Text.Json.JsonElement goldenCase = V2StandardMergeGoldenTestSupport.ReadGoldenCase("51929", caseId);

        Assert.Equal(caseId, goldenCase.GetProperty("caseId").GetString());
        Assert.Equal("51929", goldenCase.GetProperty("ic").GetString());
    }

    /// <summary>Verifies every family member declares the IC copy plan and produces owner-approved reference bytes.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-standard-merge-gen-flash-alias", "51929", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, false, "nt51929-gen-flash")]
    [InlineData("NT51929", "nt51929-standard-merge-gen-flash", "51929", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, false, "nt51929-gen-flash")]
    [InlineData("NT51932", "nt51932-standard-merge-gen-flash", "51932", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, false, "nt51932-gen-flash")]
    [InlineData("NT51923", "nt51923-standard-merge-gen-flash", "51923", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, "nt51923-gen-flash")]
    [InlineData("NT51926", "nt51926-standard-merge-gen-flash", "51926", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, "nt51926-gen-flash")]
    [InlineData("NT51917", "nt51917-standard-merge-gen-flash-alias", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, "nt51927-gen-flash")]
    [InlineData("NT51927", "nt51927-standard-merge-gen-flash", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, "nt51927-gen-flash")]
    [InlineData("NT51928", "nt51928-standard-merge-gen-flash", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, "nt51927-gen-flash")]
    [InlineData("NT51928", "nt51928-standard-merge-gen-flash", "51928", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, true, "nt51928-gen-flash")]
    public async Task TrustedV2BundleMatchesDeclaredPlanAndOwnerApprovedGoldenBytes(
        string icId,
        string profileId,
        string referenceIc,
        string expectedOutputFileName,
        int expectedDpSourceLength,
        bool expectsLdc, string caseId)
    {
        long? capacity = icId == "NT51928" ? expectsLdc ? 0x80000 : 0x40000 : null;
        Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(icId, capacity,
            expectsLdc ? [CompositionAddressSpaceIds.LdcInput] : null,
            out CompiledComposition? compiled, out _, out IReadOnlyList<CompositionIssue> issues));
        Assert.Empty(issues);
        CompiledComposition v2 = Assert.IsType<CompiledComposition>(compiled);

        Assert.Equal(profileId, v2.V2Details.ProfileId);
        Assert.Equal(icId, v2.V2Details.Provenance.Context.MemberId);
        Assert.Equal(expectedOutputFileName, v2.V2Details.OutputNamingRequirement.FileNameTemplate);
        AssertNormalDpInputContract(v2, expectedDpSourceLength);
        if (expectsLdc)
        {
            AssertNt51928LdcInputContract(v2);
        }
        IcPhysicalMapCompilationContext physical = Assert.IsType<IcPhysicalMapCompilationContext>(v2.V2Details.Provenance.Context);
        Assert.Equal(icId, physical.MemberId);
        Assert.Equal(v2.Plan.OutputInitialization.Capacity, physical.Geometry.CapacityBytes);
        Assert.NotEmpty(physical.Geometry.Regions);

        System.Text.Json.JsonElement goldenCase = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc, caseId);
        Dictionary<string, byte[]> inputs = V2StandardMergeGoldenTestSupport.ReadInputs(goldenCase.GetProperty("inputs"));
        byte[] expectedOutput = V2StandardMergeGoldenTestSupport.ReadManifestFile(goldenCase.GetProperty("expectedOutput"));
        AssertDeclaredStandardMergePlan(v2.Plan, expectedOutput.LongLength, expectsLdc);
        CompositionRunResult result = await V2StandardMergeGoldenTestSupport.PreviewAsync(v2, inputs);

        V2StandardMergeGoldenTestSupport.AssertSuccessfulGoldenOutput(
            result,
            v2,
            expectedOutput);
    }

    private static void AssertNormalDpInputContract(
        CompiledComposition composition,
        int expectedSourceLength)
    {
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(composition.V2Details);
        CompiledInputSlotRequirement dpSlot = Assert.Single(
            details.InputContract.Slots,
            slot => slot.SlotId == CompositionAddressSpaceIds.DpInput);
        CompiledSourceViewCoverageInputLengthRequirement lengthRequirement =
            Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(dpSlot.LengthRequirement);
        Assert.Empty(lengthRequirement.ExpectedOuterLengths);
        Assert.Null(lengthRequirement.UnexpectedOuterLengthIssueCode);

        AddressSpace dpInput = composition.Plan.AddressSpaces.Single(
            space => space.AddressSpaceId == CompositionAddressSpaceIds.DpInput);
        Assert.Equal(expectedSourceLength, dpInput.Length);
        Assert.Equal(InputOversizePolicy.ExtractDeclaredRange, dpInput.InputOversizePolicy);
        Assert.Empty(dpInput.AllowedInputLengths);
        Assert.Empty(dpInput.ExpectedInputLengths);
        Assert.Null(dpInput.UnexpectedInputLengthIssueCode);
    }

    private static void AssertDeclaredStandardMergePlan(
        CompositionPlan plan,
        long expectedCapacity,
        bool expectsLdc)
    {
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, plan.OutputSpaceId);
        Assert.Equal(ImageInitializationKind.Blank, plan.OutputInitialization.Kind);
        Assert.Equal(expectedCapacity, plan.OutputInitialization.Capacity);
        Assert.Equal(0xFF, plan.OutputInitialization.FillByte);

        string[] expectedOperationIds = expectsLdc
            ? ["copy-tp", "copy-dp", "copy-ldc"]
            : ["copy-tp", "copy-dp"];
        int[] expectedSequences = expectsLdc ? [100, 200, 300] : [100, 200];
        Assert.Equal(expectedOperationIds, plan.OrderedOperations.Select(static operation => operation.OperationId));
        Assert.Equal(expectedSequences, plan.OrderedOperations.Select(static operation => operation.Sequence));
        Assert.All(plan.OrderedOperations, operation =>
        {
            Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind);
            Assert.Equal(CompositionAddressSpaceIds.OutputImage, operation.TargetSpaceId);
            Assert.Equal(operation.SourceRange, operation.TargetRange);
            Assert.Equal(OverlapPolicy.Reject, operation.OverlapPolicy);
        });
    }

    private static void AssertNt51928LdcInputContract(CompiledComposition composition)
    {
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(composition.V2Details);
        CompiledInputSlotRequirement ldcSlot = Assert.Single(details.InputContract.Slots,
            slot => slot.SlotId == CompositionAddressSpaceIds.LdcInput);
        Assert.Equal("ldc", ldcSlot.Role);
        Assert.Equal(CompiledInputArtifactClass.Auxiliary, ldcSlot.ArtifactClass);
        Assert.True(ldcSlot.Required);
        Assert.Equal(CompiledInputSlotCardinality.ExactlyOne, ldcSlot.Cardinality);
        CompiledSourceViewCoverageInputLengthRequirement lengthRequirement =
            Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(ldcSlot.LengthRequirement);
        Assert.Empty(lengthRequirement.ExpectedOuterLengths);
        Assert.Null(lengthRequirement.UnexpectedOuterLengthIssueCode);
        Assert.Equal(0x62000, Assert.Single(composition.Plan.AddressSpaces,
            space => space.AddressSpaceId == CompositionAddressSpaceIds.LdcInput).Length);
    }
}
