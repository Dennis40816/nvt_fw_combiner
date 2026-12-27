using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

internal static class AuthoringInputSlotInspectionTestSupport
{
    internal const string CapabilityFingerprint =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    internal const string SourceSpace = "source-input";
    internal const string SourceSlot = "source-input-slot";
    internal const string TpSpace = CompositionAddressSpaceIds.TpInput;
    internal const string TpSlot = TpSpace + "-slot";

    /// <summary>The compiler-owned slot of the source space: a CtrlRAM replacement is one instance per binding.</summary>
    internal static string SourceSlotFor(string workflowId)
    {
        return workflowId == ExperienceIds.CtrlRamReplace ? SourceSpace : SourceSlot;
    }

    internal static ResolvedCapability CreateCapability(
        string workflowId,
        long targetStart = 0,
        string publicationToken = "headless-publication",
        CompiledValidationRequirement? validationRequirement = null,
        bool observeAbVersion = false,
        bool includeExternalProcessor = false,
        bool tpSourceView = false,
        MetadataPlanDefinition? metadataPlan = null,
        IReadOnlyList<CompiledValidationRequirement>? validationRequirements = null,
        string sourceSpaceId = SourceSpace,
        CompiledInputLengthRequirement? inputLengthRequirement = null,
        CompiledInputArtifactClass? artifactClass = null)
    {
        bool replace = workflowId is ExperienceIds.DpReplace or ExperienceIds.CtrlRamReplace;
        InputOversizePolicy sourcePolicy = workflowId switch
        {
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge =>
                InputOversizePolicy.ExtractDeclaredRange,
            ExperienceIds.CtrlRamReplace => InputOversizePolicy.TruncateWithWarning,
            _ => InputOversizePolicy.Reject,
        };
        var source = new AddressSpace(
            sourceSpaceId,
            4,
            AddressSpaceMutability.Immutable,
            inputOversizePolicy: sourcePolicy);
        var output = new AddressSpace("output-image", 8, AddressSpaceMutability.Mutable);
        List<AddressSpace> spaces = [source, output];
        ImageInitialization initialization;
        if (replace)
        {
            spaces.Insert(0, new AddressSpace("reference-base", 8, AddressSpaceMutability.Immutable));
            initialization = ImageInitialization.Reference("output-image", "reference-base", 8);
        }
        else
        {
            initialization = ImageInitialization.Blank("output-image", 8, 0xFF);
        }

        CompositionOperation operation = replace
            ? CompositionOperation.ReplaceRange(
                "replace-source",
                100,
                sourceSpaceId,
                new ByteRange(0, 4),
                "output-image",
                new ByteRange(targetStart, 4),
                OverlapPolicy.Reject,
                "Synthetic replacement.")
            : CompositionOperation.CopyRange(
                "copy-source",
                100,
                sourceSpaceId,
                new ByteRange(0, 4),
                "output-image",
                new ByteRange(targetStart, 4),
                OverlapPolicy.Reject,
                "Synthetic merge.");
        List<CompositionOperation> operations = [operation];
        if (includeExternalProcessor)
        {
            operations.Add(CompositionOperation.RunExternalProcessor(
                "refresh-integrity",
                200,
                "output-image",
                new ByteRange(0, 8),
                new ExternalProcessorInvocation(
                    "crc-worker",
                    "nvt-crc-worker",
                    [new ByteRange(0, 8)],
                    [new ByteRange(0, 8)]),
                OverlapPolicy.ReplaceExisting,
                "Synthetic external integrity refresh."));
        }

        var plan = new CompositionPlan(initialization, spaces, operations);
        string mapId = $"{workflowId}-map";
        CompiledComposition composition = CompiledCompositionTestFactory.Create(
            plan,
            new TestCompiledCompositionIdentity(
                $"synthetic-{workflowId}",
                "1.0.0",
                "NT-HEADLESS",
                workflowId,
                workflowId,
                replace ? CompositionKind.Replace : CompositionKind.Merge),
            observeAbVersion
                ? CompiledOutputNamingRequirement.AbCodeV1Template
                : $"synthetic-{workflowId}.bin",
            icNumberInputMode: replace
                ? IcNumberInputMode.SingleSelector
                : null,
            validationRequirements: validationRequirements ??
                (validationRequirement is null ? null : [validationRequirement]),
            mapId: mapId,
            inputRolesByAddressSpace: observeAbVersion
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [sourceSpaceId] = "tp-a",
                }
                : null,
            outputRequiredTokenIds: observeAbVersion
                ? ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"]
                : null,
            allowOutputOverride: false,
            inputLengthRequirement: inputLengthRequirement ?? (tpSourceView
                ? new CompiledSourceViewCoverageInputLengthRequirement()
                : null),
            nonReferenceArtifactClass: artifactClass ?? (tpSourceView ? CompiledInputArtifactClass.TpFirmware : null));
        // An IC metadata plan is admitted only beside the exact IC context its entries were declared from.
        if (metadataPlan?.Entries is [{ IcContext: { } context }, ..])
        {
            composition = IcCompilationContractTestFixture.Recontextualize(composition, context);
            mapId = context.MapId;
        }
        var identity = new CapabilityRouteIdentity(
            "NT-HEADLESS",
            workflowId,
            "none",
            mapId);
        var token = new ResolutionToken(publicationToken);
        return new ResolvedCapability(
            identity,
            CapabilityFingerprint,
            composition,
            Decision(identity, CapabilityAuthoringAvailability.Available),
            Decision(identity, CapabilityPublicationStatus.TestOnly),
            Decision(identity, CapabilityEvidenceStatus.SyntheticOracle),
            (metadataPlan ?? MetadataPlanDefinition.Empty).Resolve(token),
            token);
    }

    /// <summary>Calls the owner retention directly. It is not evidence for the resolver wiring, which the Bootstrap tests cover.</summary>
    internal static AuthoringInputSlotStatus InspectWithWorkflowOwner(
        ResolvedCapability capability, AuthoringRevision revision, InputSelectionMemberReadiness readiness,
        string addressSpaceId, ReadOnlyMemory<byte>? capturedBytes, string? selectedPathHint = null)
    {
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.Inspect(
            capability, revision, readiness, addressSpaceId, capturedBytes, selectedPathHint);
        return capability.Identity.WorkflowId switch
        {
            ExperienceIds.StandardMerge => StandardMergeAuthoringExperience.RetainStandardTpSvn(capability, status, capturedBytes),
            ExperienceIds.AbMerge => AbMergeAuthoringExperience.RetainAbTpSvn(capability, status),
            _ => status,
        };
    }

    internal static ResolvedCapabilityRoute CreateRoute(string workflowId)
    {
        var identity = new CapabilityRouteIdentity(
            "NT-HEADLESS",
            workflowId,
            workflowId == ExperienceIds.AbMerge ? "selector-free" : "none",
            $"{workflowId}-map");
        var contract = new CanonicalCapabilityCompilationContract(
            $"synthetic-{workflowId}",
            "1.0.0",
            "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
            [$"{workflowId}-map"],
            CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId);
        string fingerprint = CapabilityDefinitionFingerprint.Compute(
            identity,
            contract.ProfileId,
            contract.ProfileVersion,
            contract.TrustedDefinitionSha256,
            contract.AllowedMapVariantIds,
            contract.CompilerSemanticId,
            contract.SemanticBindingIds);
        var definition = new CanonicalDynamicCapabilityDefinition(
            identity,
            fingerprint,
            contract,
            Decision(identity, fingerprint, CapabilityAuthoringAvailability.Available),
            Decision(identity, fingerprint, CapabilityPublicationStatus.TestOnly),
            Decision(identity, fingerprint, CapabilityEvidenceStatus.SyntheticOracle));
        return new ResolvedCapabilityRoute(
            definition,
            new ResolutionToken("headless-pending-publication"));
    }

    internal static PinnedCapabilityDecision<T> Decision<T>(
        CapabilityRouteIdentity identity,
        T value)
        where T : struct, Enum
    {
        return Decision(identity, CapabilityFingerprint, value);
    }

    internal static PinnedCapabilityDecision<T> Decision<T>(
        CapabilityRouteIdentity identity,
        string capabilityFingerprint,
        T value)
        where T : struct, Enum
    {
        return new PinnedCapabilityDecision<T>(
            $"headless-{typeof(T).Name}",
            identity.RouteId,
            capabilityFingerprint,
            value,
            "synthetic-headless-contract");
    }
}
