// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcNamingConsumerTests
{
    private const string ConsumerFingerprint = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private sealed record NamingExecution(
        OutputNameResolution Resolution, CompositionOutputPreparation Preparation,
        CompositionRunRequest Request);

    private static NamingExecution ExecuteConsumer(IcNamingConsumerCase item,
        CompiledOutputNamingRequirement naming, DateTimeOffset instant)
    {
        CompiledComposition composition = ConsumerComposition(item, naming);
        ResolutionToken token = new("naming-consumer-publication");
        MetadataPlanDefinition metadata = naming.RuleId is null ? new MetadataPlanDefinition([])
            : BuiltInV2RegistrationRegistry.StandardMergeByIc[item.Product.V2Details.Provenance.Context.MemberId].CreateMetadataPlan(composition);
        ResolvedMetadataPlan plan = metadata.Resolve(token);
        CapabilityRouteIdentity identity = new(item.Product.V2Details.Provenance.Context.MemberId, composition.V2Details.ExperienceId,
            "selector-free", composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        ResolvedCapability capability = new(identity, ConsumerFingerprint, composition,
            ConsumerDecision(identity, "authoring", CapabilityAuthoringAvailability.Available),
            ConsumerDecision(identity, "publication", CapabilityPublicationStatus.TestOnly),
            ConsumerDecision(identity, "evidence", CapabilityEvidenceStatus.ContractOnly), plan, token);
        composition = capability.CompiledComposition;
        Dictionary<string, byte[]> bytes = composition.Plan.AddressSpaces.Where(static space =>
                space.Mutability == AddressSpaceMutability.Immutable)
            .ToDictionary(static space => space.AddressSpaceId, static space => new byte[checked((int)space.Length)], StringComparer.Ordinal);
        ActiveSessionSnapshot session = ConsumerSession(capability, bytes);
        AcceptedOutputNamingPublication? publication = AcceptedOutputNamingInspection.TryAcceptForCompiledRenderer(session);
        TopologySelection? topology = composition.IsV2AbMergeRuntimeRoute
            ? (composition.V2Details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.TopologySelection : null;
        InputArtifactBinding[] bindings = [.. composition.V2Details.InputContract.SpaceBindings.Select(binding =>
        {
            CompiledInputSlotRequirement slot = Assert.Single(composition.V2Details.InputContract.Slots,
                candidate => candidate.SlotId == binding.SlotId);
            return new InputArtifactBinding(binding.AddressSpaceId, binding.SlotId, binding.AddressSpaceId,
                binding.AddressSpaceId + ".bin", slot.ArtifactClass, FileStamp.FromBytes(bytes[binding.AddressSpaceId]));
        })];
        InputArtifactSummary[] summaries = [.. bindings.Select(binding => new InputArtifactSummary(
            binding.AddressSpaceId, binding.ArtifactId, bytes[binding.AddressSpaceId].LongLength,
            FileStamp.FromBytes(bytes[binding.AddressSpaceId]).Sha256, binding.OriginalFileName))];
        CompositionRunRequest request = new("naming-consumer", composition, bindings, naming.FileNameTemplate,
            abMergeTopologySelection: topology, outputNamingInspection: publication?.Inspection,
            outputNamingAdmission: publication?.Admission, resolvedCapability: capability);

        OutputNameResolution resolution = CompiledOutputNameResolver.Resolve(request, bytes, summaries, instant);
        CompositionOutputPreparation preparation = AcceptedSessionOutputNameResolver.Resolve(session, capability, instant, topology);

        Assert.Null(IcContractStructuralComparer.FirstDifference(resolution.FileName, preparation.OutputName.FileName, "AcceptedName"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(resolution.Summary, preparation.OutputName.OutputNaming, "AcceptedTokens"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(resolution.Issues, preparation.OutputName.Issues, "AcceptedIssues"));
        return new NamingExecution(resolution, preparation, request);
    }

    private static CompiledComposition ConsumerComposition(IcNamingConsumerCase item, CompiledOutputNamingRequirement naming)
    {
        CompiledComposition source = item.Product;
        if (naming.RendererKind == CompiledOutputNameRendererKind.Static)
        {
            // Static naming does not consume bytes or a physical map. This
            // naming-only shell avoids manufacturing runtime-reference proofs
            // for the unrelated Replace execution plan. No plan is executed.
            CompositionPlan plan = new(ImageInitialization.Blank("output", 1, 0xFF),
                [new AddressSpace("naming-input", 1, AddressSpaceMutability.Immutable), new AddressSpace("output", 1, AddressSpaceMutability.Mutable)],
                [CompositionOperation.CopyRange("naming-copy", 0, "naming-input", new ByteRange(0, 1), "output", new ByteRange(0, 1),
                    OverlapPolicy.Reject, "A compiled input contract needs one slot.")]);
            source = CompiledCompositionTestFactory.Create(plan,
                new TestCompiledCompositionIdentity("naming-consumer", "1.0.0", item.Product.V2Details.Provenance.Context.MemberId,
                    ExperienceIds.StandardMerge, ExperienceIds.StandardMerge, CompositionKind.Merge),
                "naming-consumer.bin");
        }
        V2CompiledCompositionDetails details = source.V2Details;
        V2CompiledCompositionDetails candidate = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, details.Provenance, details.InputContract, details.RegionAccessContract,
            naming, details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab);
        return source.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable
            ? CompiledComposition.CreateV2RuntimeExecutable(source.Plan, candidate)
            : CompiledComposition.CreateV2(source.Plan, candidate);
    }

    private static ActiveSessionSnapshot ConsumerSession(ResolvedCapability capability, Dictionary<string, byte[]> bytes)
    {
        CompiledComposition composition = capability.CompiledComposition;
        AuthoringRevision revision = new(1);
        AuthoringInputSlotStatus[] statuses = [.. composition.V2Details.InputContract.SpaceBindings.Select(binding =>
            new AuthoringInputSlotStatus(capability.Identity, capability.ResolutionToken, revision, ConsumerFingerprint,
                composition.CompilationFingerprint,
                new InputSelectionMemberReadiness(binding.SlotId, true, ResolvedChildReadiness.Ready, true, null, null),
                binding.AddressSpaceId, AuthoringSlotLifecycle.Verified, FileStamp.FromBytes(bytes[binding.AddressSpaceId]),
                inspection: null, selectedPathHint: binding.AddressSpaceId + ".bin", acceptedBytes: bytes[binding.AddressSpaceId]))];
        AuthoringSlotState[] slots = [.. statuses.Select(status => new AuthoringSlotState(status.SlotId,
            status.SelectedPathHint, status.FileStamp, AuthoringSlotLifecycle.Verified,
            acceptedBytes: bytes[status.AddressSpaceId]))];
        FirmwareArtifactPayload[] artifacts = [.. bytes.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(
            new MetadataInspectionRequest(capability.MetadataPlan, revision.Value, artifacts));
        return new ActiveSessionSnapshot(composition.V2Details.ExperienceId, capability.ResolutionToken, revision,
            capability.Identity.RouteId, ConsumerFingerprint, capability.ExecutionAdmitted, capability.Identity.IcId,
            "selector-free", capability.Identity.MapVariant, [], [], slots, null, null,
            [new AuthoringDerivedPublication(AuthoringDerivedResultKind.Inspection, "synthetic-naming-inputs", composition.CompilationFingerprint)],
            composition.CompilationFingerprint, capability, statuses, metadataInspection: snapshot);
    }

    private static PinnedCapabilityDecision<T> ConsumerDecision<T>(CapabilityRouteIdentity identity, string id, T value)
        where T : struct, Enum
    {
        return new PinnedCapabilityDecision<T>(id, identity.RouteId, ConsumerFingerprint, value, "synthetic-naming-consumer");
    }

    private static void AssertOverrideEquality(NamingExecution product, NamingExecution candidate)
    {
        // The real admission owner also rejects overrides for unverified names,
        // even when the profile's allowOverride declaration is true.
        Exception? productError = Record.Exception(() =>
        {
            _ = product.Resolution.WithExplicitOverride(product.Request.CompiledComposition, "custom.bin");
        });
        Exception? candidateError = Record.Exception(() =>
        {
            _ = candidate.Resolution.WithExplicitOverride(candidate.Request.CompiledComposition, "custom.bin");
        });
        Assert.Equal(productError?.GetType(), candidateError?.GetType());
        Assert.Equal(productError?.Message, candidateError?.Message);
        if (productError is null)
        {
            OutputNameResolution left = product.Resolution.WithExplicitOverride(product.Request.CompiledComposition, "custom.bin");
            OutputNameResolution right = candidate.Resolution.WithExplicitOverride(candidate.Request.CompiledComposition, "custom.bin");
            Assert.Equal("custom.bin", left.FileName);
            Assert.Null(IcContractStructuralComparer.FirstDifference(left, right, "Override"));
        }
    }
}
