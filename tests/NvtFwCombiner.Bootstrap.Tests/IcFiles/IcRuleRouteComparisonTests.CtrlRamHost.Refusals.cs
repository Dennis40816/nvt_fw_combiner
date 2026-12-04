// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains source-independent refusals and rejects artifacts from the other source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>A missing replacement or truncated active source retains the complete existing refusal.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task CtrlRamPublicHostInputRefusalsMatchV2(bool truncatedDiff)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-input-refusal");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            (Dictionary<string, byte[]> inputs, Dictionary<string, string> paths) = CtrlRamHostRefusalInputs(workspace, v2, truncatedDiff);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "cascade", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "cascade", paths, inputs);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.NotEmpty(expected.Issues);
            Assert.Contains(expected.Issues, issue => issue.Code == (truncatedDiff
                ? CompositionIssueCodes.InputAddressSpaceLengthMismatch : CompositionPlanningIssueCodes.InputArtifactReadFailed));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
        }

        /// <summary>A short AB reference compares complete host and source refusals at their respective boundaries.</summary>
        [Theory]
        [InlineData("NT51919", "nt51929-fw200-single-auto-prj-594-20260717", false, false)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", false, false)]
        [InlineData("NT51932", "nt51929-fw200-single-auto-prj-594-20260717", false, false)]
        public async Task AbCtrlRamPublicHostDamagedReferenceRefusalsMatchV2(
            string ic, string caseId, bool sourceAvailable, bool hostSucceeded)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            await Comparison.AbCtrlRamDamagedReferenceRefusalsAsync(ic, caseId, shortReference: true, sourceAvailable, hostSucceeded);
        }

        /// <summary>Damaged references retain complete source refusals or availability and the actual host outcome.</summary>
        [Theory]
        [InlineData("NT51919", "nt51929-fw200-single-auto-prj-594-20260717", false, true, false)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", false, true, false)]
        [InlineData("NT51932", "nt51929-fw200-single-auto-prj-594-20260717", false, true, false)]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", false, false, false)]
        [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", true, false, true)]
        [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", false, false, false)]
        [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", true, false, true)]
        public async Task AbCtrlRamPublicHostOtherDamagedReferenceRefusalsMatchV2(
            string ic, string caseId, bool shortReference, bool sourceAvailable, bool hostSucceeded)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            await Comparison.AbCtrlRamDamagedReferenceRefusalsAsync(ic, caseId, shortReference, sourceAvailable, hostSucceeded);
        }
    }

    private async Task AbCtrlRamDamagedReferenceRefusalsAsync(
        string ic, string caseId, bool shortReference, bool sourceAvailable, bool hostSucceeded)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-reference-refusal");
        Dictionary<string, byte[]> inputs = AbCtrlRamHostInputs(ic, "single", caseId);
        int originalLength = inputs[CompositionSlotIds.ReplaceBase].Length;
        DamageCtrlRamHostReference(ic, inputs, shortReference);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs, new AbCtrlRamDraftState());
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs, new AbCtrlRamDraftState());

        V2BuiltInFirmwareSource source = new();
        CapabilityRouteIdentity identity = source.ResolveAbReferenceRoute(ic, "single").Require();
        FirmwareArtifactPayload reference = new(CompositionAddressSpaceIds.ReferenceBase, inputs[CompositionSlotIds.ReplaceBase]);
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> expectedSource = source.ReadAbCtrlRamRoute(identity, reference);
        BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> actualSource = products.DynamicSource.ReadAbCtrlRamRoute(identity, reference);

        if (hostSucceeded)
        {
            Assert.Equal(originalLength - 1L, reference.LengthBytes);
            ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
            Assert.Null(session.DraftState);
            Assert.True(session.ExecutionAdmitted);
            Assert.True(session.HasCurrentInputInspection);
            CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
                await v2.CtrlRamAuthoring.GetActionReadinessAsync(ic, "single", paths, session, TestContext.Current.CancellationToken));
            Assert.Empty(readiness.Preview.Blockers);
            Assert.Empty(readiness.Build.Blockers);
        }

        Assert.Multiple(
            () =>
            {
                Assert.Equal(hostSucceeded, expected.Succeeded);
                Assert.Equal(hostSucceeded, actual.Succeeded);
                Assert.Equal(hostSucceeded, expected.Issues.Count == 0);
                Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Host.Issues"));
            },
            () =>
            {
                // The theory declares the V2 outcome; neither source selects which assertions run.
                if (sourceAvailable)
                {
                    BuiltInAbCtrlRamRoute expectedRoute = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Available>(expectedSource).Value;
                    BuiltInAbCtrlRamRoute actualRoute = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Available>(actualSource).Value;
                    Assert.Equal(expectedRoute.NativeCount, actualRoute.NativeCount);
                    Assert.Equal(expectedRoute.LocalBankRange, actualRoute.LocalBankRange);
                    Assert.Empty(CompositionDifferences(expectedRoute.Layout, actualRoute.Layout));
                }
                else
                {
                    BuiltInFirmwareSourceRefusal v2Refusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(expectedSource).Refusal;
                    BuiltInFirmwareSourceRefusal icRefusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(actualSource).Refusal;
                    Assert.Equal(v2Refusal.Kind, icRefusal.Kind);
                    Assert.NotEmpty(v2Refusal.CompilationIssues);
                    Assert.Empty(IcContractStructuralComparer.AllDifferences(v2Refusal.CompilationIssues, icRefusal.CompilationIssues, "Source.Issues"));
                }
            });
        if (hostSucceeded)
        {
            await AssertCtrlRamHostRunsEqualAsync(ic, "single", inputs, null, workspace);
        }
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Selecting Cascade for a Single AB reference preserves the existing count or length refusal.</summary>
        [Theory]
        [InlineData("NT51919", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
        [InlineData("NT51929", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
        [InlineData("NT51932", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
        [InlineData("NT51950", "cascade", "nt51950-fw200-single-auto-prj-676-20260717")]
        [InlineData("NT51951", "cascade", "nt51951-fw200-single-auto-prj-695-20260718")]
        public async Task AbCtrlRamPublicHostSelectionCountRefusalMatchesV2(string ic, string number, string caseId)
        {
            using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-selection-count");
            Dictionary<string, byte[]> inputs = Comparison.AbCtrlRamHostInputs(ic, "single", caseId);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, new AbCtrlRamDraftState());
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, new AbCtrlRamDraftState());

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.Equal(expected.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal),
                actual.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
            Assert.DoesNotContain(actual.Issues, static issue => issue.Code == CanonicalCapabilityCompilationContract.SourceMismatchIssueCode);
        }

        /// <summary>Both directions of source mixing still refuse with the unchanged source-mismatch code.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task CtrlRamPublicHostRejectsForeignSourceArtifact(bool icArtifact)
        {
            (CompiledComposition expected, CompiledComposition actual) = Comparison.CompileBankIdentityComparison();
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(!icArtifact);
            ResolvedCapabilityRoute route = Assert.IsType<ResolvedCapabilityRoute>(host.Catalog.ResolveDynamicRoute(identity.RouteId).Route);

            CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
                route.BindCompilation(icArtifact ? actual : expected));

            Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
        }
    }

    private static (Dictionary<string, byte[]> Inputs, Dictionary<string, string> Paths) CtrlRamHostRefusalInputs(
        TempWorkspace workspace, CompositionHostServices v2, bool truncatedDiff)
    {
        Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw141-cascade2-auto-prj-597-20260717", 0x40000);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        if (truncatedDiff)
        {
            ActiveSessionSnapshot selected = PrepareCtrlRamHost(v2, "NT51926", "cascade", paths, inputs, null);
            CompiledComposition composition = Assert.IsType<ResolvedCapability>(selected.ExactCapability).CompiledComposition;
            CompiledInputSpaceBinding active = composition.V2Details.InputContract.SpaceBindings.First(static binding =>
                binding.AddressSpaceId != CompositionAddressSpaceIds.ReferenceBase);
            inputs[active.AddressSpaceId] = [];
            paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        }
        else
        {
            _ = paths.Remove("replace-ctrlram-diff");
            _ = inputs.Remove("replace-ctrlram-diff");
            _ = inputs.Remove("replace-ctrlram-normal");
        }
        return (inputs, paths);
    }

    private static void DamageCtrlRamHostReference(string ic, Dictionary<string, byte[]> inputs, bool shortReference)
    {
        byte[] bytes = inputs[CompositionSlotIds.ReplaceBase];
        V2BuiltInFirmwareSource source = new();
        CapabilityRouteIdentity identity = source.ResolveAbReferenceRoute(ic, "single").Require();
        BuiltInAbCtrlRamRoute route = source.ReadAbCtrlRamRoute(identity,
            new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, bytes)).Require();
        if (shortReference)
        {
            // Exact canonical layouts have no runtime envelope, so this removes one byte rather than keeping one.
            // The public host may classify the remaining prefix as Standard Flash even when the AB source refuses.
            inputs[CompositionSlotIds.ReplaceBase] =
                route.Layout.V2Details.Provenance.PhysicalContext.SourceEnvelope is null ? bytes[..^1] : bytes[..1];
            return;
        }
        int bankStart = bytes.Length / 2;
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes.AsSpan(bankStart),
            route.Layout.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution, out FirmwareConfigMetadata metadata, out _));
        bytes[checked(bankStart + (int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 2;
    }
}
