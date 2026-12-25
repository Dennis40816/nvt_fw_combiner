// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Accepted reference lengths bind to one exact refusal issue.</summary>
public sealed partial class CtrlRamBlockingLocationTests
{
    /// <summary>Only the carried issue receives accepted lengths, even among otherwise equal issues.</summary>
    [Fact]
    public void AllowedLengthsAttachOnlyToExactIssueInstance()
    {
        CompositionIssue carried = new(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
            "Unsupported reference length.", CompositionSlotIds.ReplaceBase);
        CompositionIssue lookalike = new(carried.Code, carried.Message, carried.OperationId);
        BuiltInFirmwareSourceRefusal refusal = new(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            "CtrlRam.ReferenceLength")
        {
            CompilationIssues = [lookalike, carried],
            ReferenceLength = new BuiltInReferenceLengthRefusal(carried, [0x37000, 0x80000]),
        };

        // The refused length lies outside the carried set, as the refusal factory requires.
        byte[] reference = new byte[0x40000];
        Reference("nt51951-fw200-cascade2-auto-prj-599-20260731").CopyTo(reference, 0);
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade",
            reference, "replace-ctrlram-diff",
            new byte[0x1400], new ReferenceLengthRefusalSource(refusal));

        Assert.Equal(carried.Code, lookalike.Code);
        Assert.Equal(carried.Message, lookalike.Message);
        Assert.Equal(carried.OperationId, lookalike.OperationId);
        Assert.NotSame(lookalike, carried);
        Assert.Equal(2, context.ValidationIssues.Count);
        Assert.Equal(2, context.Findings.Count);
        Assert.Same(lookalike, context.Findings[0].Issue);
        Assert.Same(carried, context.Findings[1].Issue);
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            reference.LongLength, null, null, null), context.Findings[0].DiagnosticEvidence);
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            reference.LongLength, null, null, null, [0x37000, 0x80000]), context.Findings[1].DiagnosticEvidence);
    }

    /// <summary>
    /// A refused reference carries accepted lengths only when its route declares no reference envelope.
    /// NT51950 single also accepts references longer than 0x40000, so 0x37000 / 0x40000 is not the
    /// complete accepted set; NT51929 single accepts exactly 0x40000.
    /// </summary>
    [Theory]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", 0x37001L, null)]
    [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40001L, new long[] { 0x40000 })]
    public void InspectionAttachesAllowedLengthsOnlyWithoutReferenceEnvelope(
        string icId, string caseId, long referenceLength, long[]? allowedLengths)
    {
        JsonElement[] artifacts = [.. CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId)
            .GetProperty("artifacts").EnumerateArray()];
        byte[] validBase = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifacts.Single(
            static artifact => artifact.GetProperty("artifactId").GetString() == "tp-input")));
        byte[] invalidBase = [.. validBase, 0x00];
        byte[] replacement = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifacts.Single(
            static artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin")));
        ReplaceInputSlot nfSlot = BootstrapTestHost.Services.CtrlRamAuthoring
            .GetDiscoveryDisplay(icId, IcNumberSelectionTokens.SingleChip)
            .InputSlots.Single(static slot => slot.SlotId == "replace-ctrlram-nf");
        const string basePath = "invalid-reference.bin";
        const string replacementPath = "nf-ctrlram.bin";

        FirmwareInspectionSnapshot inspection = BuiltInFirmwareInspection.InspectFirmwareBatch(
                BootstrapTestHost.Canonical,
                icId, FirmwareInspectionWorkflow.CtrlRamReplace,
                [
                    new FirmwareInspectionSnapshotInput(CompositionSlotIds.ReplaceBase, basePath,
                        CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                        AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                    new FirmwareInspectionSnapshotInput(nfSlot.SlotId, replacementPath,
                        AddressSpaceId: nfSlot.AddressSpaceId),
                ],
                path => path == basePath ? invalidBase : replacement)
            .Single(static result => result.InspectionId == CompositionSlotIds.ReplaceBase).Inspection;

        Assert.Equal(referenceLength, invalidBase.LongLength);
        CompositionIssue issue = Assert.Single(inspection.AuthoringCompilationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Contains("accepted exact reference lengths are", issue.Message, StringComparison.Ordinal);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(inspection.AuthoringCompilationFindings);
        Assert.Same(issue, finding.Issue);
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            referenceLength, null, null, null, allowedLengths), finding.DiagnosticEvidence);
    }

    private sealed class ReferenceLengthRefusalSource(BuiltInFirmwareSourceRefusal refusal) : IBuiltInFirmwareSource
    {
        private readonly IBuiltInFirmwareSource _source = CompositionHostServices.CreateBuiltInFirmwareSource();

        public BuiltInProfileAdmission? Current => _source.Current;

        public bool HasCtrlRamBranch(LegacyCombinerPostbuildCommandPlan plan)
        {
            return _source.HasCtrlRamBranch(plan);
        }

        public (NvtFwCombiner.Domain.Firmware.Integrity.VendorFooterReadResult Payload,
            NvtFwCombiner.Domain.Firmware.Integrity.VendorFooterIntent? Intent) ReadCtrlRamBaseFooter(
            string icId, ReadOnlySpan<byte> bytes)
        {
            return _source.ReadCtrlRamBaseFooter(icId, bytes);
        }

        public BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
            LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(refusal);
        }

        public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
        {
            return _source.CreateCatalogBindings();
        }

        public (IReadOnlyList<Application.UiPorts.VendorChoice> Vendors,
            IReadOnlyDictionary<string, IReadOnlyList<Application.UiPorts.VendorCapability>> Capabilities)
            ReadVendorOptions(string routeId)
        {
            return _source.ReadVendorOptions(routeId);
        }

        public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
        {
            return _source.CreateDynamicCompiler();
        }

        public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
        {
            return _source.LoadConfigurationFamily();
        }

        public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
        {
            return _source.ReadAdmissionStatus();
        }

        public BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
            string icId, V2LogicalOutputCompileRequest request)
        {
            return _source.ReadGeneralMergeContracts(icId, request);
        }

        public BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
            string icId, V2LogicalOutputCompileRequest request)
        {
            return _source.CompileLogicalOutput(icId, request);
        }

        public BuiltInFirmwareSourceResult<CapabilityRouteIdentity> ResolveAbReferenceRoute(string icId, string number)
        {
            return _source.ResolveAbReferenceRoute(icId, number);
        }

        public BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> ReadAbCtrlRamRoute(
            CapabilityRouteIdentity identity, FirmwareArtifactPayload reference)
        {
            return _source.ReadAbCtrlRamRoute(identity, reference);
        }

        public AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference)
        {
            return _source.ValidateAbReference(layout, reference);
        }

        public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
        {
            return _source.ReadPostbuildProfile(processorId);
        }

        public BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion)
        {
            return _source.ReadTpFlashMap(icId, commonFwVersion);
        }

        public BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId)
        {
            return _source.ReadExternalInvocation(processorId);
        }

        public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId)
        {
            return _source.ReadCtrlRamBaseNvtEndFlag(icId);
        }

        public BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition> ResolveMetadataDefinition(
            FirmwareMetadataStructureDefinitionReferenceDocument reference)
        {
            return _source.ResolveMetadataDefinition(reference);
        }

        public BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateCapabilityDisclosure(
            IReadOnlyList<CanonicalCapabilityDefinition> definitions,
            IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
        {
            return _source.CreateCapabilityDisclosure(definitions, dynamicDefinitions);
        }

        public BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>> CreateFullImageMetadataPlans()
        {
            return _source.CreateFullImageMetadataPlans();
        }
    }
}
