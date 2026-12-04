// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares product compiles by their complete effective inputs within this comparison class.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private (CompiledComposition? Composition, IReadOnlyList<CompositionIssue> Issues) CompileRegisteredProduct(
        BuiltInV2Registration registration, long length, TopologySelection? topology, string[] slots,
        FirmwareArtifactPayload[] artifacts, string? explicitMapId = null)
    {
        return products.GetOrCompile("registered", new
        {
            registration.IcId,
            registration.ProfileId,
            registration.ProfileVersion,
            registration.WorkflowId,
            registration.MapVariantSetId,
            registration.BundleContentHash,
            length,
            topology,
            slots,
            explicitMapId,
            Artifacts = artifacts.Select(static artifact => new
            {
                artifact.ArtifactId,
                Hash = IcRuleComparisonProducts.HashBytes(artifact.Bytes),
            }).ToArray(),
        }, () =>
        {
            registration.TryCompile(length, topology, slots, artifacts,
                out CompiledComposition? composition, out IReadOnlyList<CompositionIssue> issues, explicitMapId);
            return (composition, issues);
        });
    }

    private V2CompositionPlanCompileResult CompileGeneralMergeProduct(string icId, long capacity, ExplicitMapping mapping, byte fillByte = 0)
    {
        GeneralMergeV2CandidateRegistration registration = BuiltInV2RegistrationRegistry.GeneralMergeByIc[icId];
        return products.GetOrCompile("general-merge", new { icId, capacity, mapping, fillByte },
            () => registration.Bundle.CompileLogicalOutput(registration.ProfileId, registration.ProfileVersion, icId,
                new V2LogicalOutputCompileRequest(new GeneralMergeOutputInitializer(capacity, fillByte),
                    [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping])));
    }

    private V2CompositionPlanCompileResult CompileGeneralReplaceProduct(string icId, long capacity,
        AddressSpace[] spaces, ExplicitMapping[] mappings)
    {
        return products.GetOrCompile("general-replace", new { icId, capacity, spaces, mappings },
            () => BuiltInV2RegistrationRegistry.GeneralReplaceByIc[icId].Compile(capacity, spaces, mappings));
    }
}
