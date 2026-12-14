using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Golden migration evidence for canonical V2 Standard Merge families.</summary>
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

    /// <summary>Verifies every family member declares the V2 copy plan and produces owner-approved reference bytes.</summary>
    [Theory]
    [InlineData("nt51929-standard-merge", "b57bb9346535041d93d659f4173d0fdad659fe506e2d2b93fedb46af8e304011", "NT51919", "nt51919-standard-merge-gen-flash-alias", "51929", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, true, false, "nt51929-gen-flash")]
    [InlineData("nt51929-standard-merge", "b57bb9346535041d93d659f4173d0fdad659fe506e2d2b93fedb46af8e304011", "NT51929", "nt51929-standard-merge-gen-flash", "51929", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, false, false, "nt51929-gen-flash")]
    [InlineData("nt51929-standard-merge", "b57bb9346535041d93d659f4173d0fdad659fe506e2d2b93fedb46af8e304011", "NT51932", "nt51932-standard-merge-gen-flash", "51932", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x6000, false, false, "nt51932-gen-flash")]
    [InlineData("nt51923-standard-merge", "26707141ccf58dc3da87e755f41b9851af44914c6a5b14e1dc81f7cd099dbbcd", "NT51923", "nt51923-standard-merge-gen-flash", "51923", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, false, "nt51923-gen-flash")]
    [InlineData("nt51923-standard-merge", "26707141ccf58dc3da87e755f41b9851af44914c6a5b14e1dc81f7cd099dbbcd", "NT51926", "nt51926-standard-merge-gen-flash", "51926", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, false, "nt51926-gen-flash")]
    [InlineData("nt51927-standard-merge", "59b51e5357fd7567315c6cc85289e2d5d78783e6ed027c421409c4a7f8cc6584", "NT51917", "nt51917-standard-merge-gen-flash-alias", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, false, "nt51927-gen-flash")]
    [InlineData("nt51927-standard-merge", "59b51e5357fd7567315c6cc85289e2d5d78783e6ed027c421409c4a7f8cc6584", "NT51927", "nt51927-standard-merge-gen-flash", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, false, "nt51927-gen-flash")]
    [InlineData("nt51928-standard-merge", "0a511dbcfac0cfb6dcfc1a6faf5fe5818b6d0f6b3e267d6531c518c2917e949e", "NT51928", "nt51928-standard-merge-gen-flash", "51927", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, false, "nt51927-gen-flash")]
    [InlineData("nt51928-standard-merge", "0a511dbcfac0cfb6dcfc1a6faf5fe5818b6d0f6b3e267d6531c518c2917e949e", "NT51928", "nt51928-standard-merge-gen-flash", "51928", "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", 0x40000, false, true, "nt51928-gen-flash")]
    public async Task TrustedV2BundleMatchesDeclaredPlanAndOwnerApprovedGoldenBytes(
        string bundleDirectory,
        string bundleContentHash,
        string icId,
        string profileId,
        string referenceIc,
        string expectedOutputFileName,
        int expectedDpSourceLength,
        bool expectsRegionSetAlias,
        bool expectsLdc, string caseId)
    {
        CompiledComposition v2 = V2StandardMergeGoldenTestSupport.CompileV2(
            V2StandardMergeGoldenTestSupport.LoadDeployedCatalog(bundleDirectory, bundleContentHash),
            profileId,
            icId switch
            {
                "NT51917" or "NT51919" or "NT51929" or "NT51932" => "0.7.0",
                "NT51927" => "0.8.1",
                "NT51928" => "0.9.1",
                _ => "0.6.0",
            },
            icId,
            requestedMapCapacity: icId == "NT51928" ? expectsLdc ? 0x80000 : 0x40000 : null,
            selectedInputSlotIds: expectsLdc
                ? [CompositionAddressSpaceIds.LdcInput]
                : null);

        Assert.Equal(profileId, v2.V2Details.ProfileId);
        Assert.Equal(icId, v2.V2Details.Provenance.Context.MemberId);
        Assert.Equal(expectedOutputFileName, v2.V2Details.OutputNamingRequirement.FileNameTemplate);
        AssertNormalDpInputContract(v2, expectedDpSourceLength);
        if (expectsLdc)
        {
            AssertNt51928LdcInputContract(v2);
        }
        AssertRegionSetProvenance(v2, expectsRegionSetAlias);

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

    private static void AssertRegionSetProvenance(CompiledComposition composition, bool expectsAlias)
    {
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(composition.V2Details);
        FirmwareFactProvenance[] regionSetProvenance =
        [
            .. details.Provenance.ResolvedMap.FactProvenance.Where(static candidate =>
                candidate.EffectiveKey.FactKind == FirmwareFactKind.RegionSet),
        ];
        Assert.NotEmpty(regionSetProvenance);
        if (expectsAlias)
        {
            FirmwareFactProvenance provenance = Assert.Single(
                regionSetProvenance,
                static candidate => candidate.AliasChain.Count != 0);
            Assert.All(
                regionSetProvenance.Where(static candidate =>
                    candidate.AliasChain.Count == 0),
                AssertDirectProvenance);
            (string EffectiveMapId, string EffectiveFactId, string SourceMemberId, string SourceMapId, string SourceFactId, string AliasId) = composition.V2Details.Provenance.Context.MemberId switch
            {
                "NT51919" => (
                    "nt51919-standard-merge-256k",
                    "nt51919-standard-merge-flash",
                    "NT51929",
                    "nt51929-standard-merge-256k",
                    "nt51929-nt51932-standard-merge-flash",
                    "nt51919-standard-merge-region-set-alias"),
                _ => throw new Xunit.Sdk.XunitException($"Unexpected region-set alias for {composition.V2Details.Provenance.Context.MemberId}."),
            };

            Assert.Equal(composition.V2Details.Provenance.Context.MemberId, provenance.EffectiveKey.MemberId);
            Assert.Equal(EffectiveMapId, provenance.EffectiveKey.MapId);
            Assert.Equal(EffectiveFactId, provenance.EffectiveKey.FactId);
            Assert.Equal(SourceMemberId, provenance.DirectSourceKey.MemberId);
            Assert.Equal(SourceMapId, provenance.DirectSourceKey.MapId);
            Assert.Equal(SourceFactId, provenance.DirectSourceKey.FactId);
            Assert.Equal(AliasId, Assert.Single(provenance.AliasChain).AliasId);
            return;
        }

        Assert.All(regionSetProvenance, AssertDirectProvenance);
    }

    private static void AssertDirectProvenance(FirmwareFactProvenance provenance)
    {
        Assert.Empty(provenance.AliasChain);
        Assert.Equal(provenance.EffectiveKey, provenance.DirectSourceKey);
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
        Assert.Equal(0, plan.OutputInitialization.FillByte);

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
