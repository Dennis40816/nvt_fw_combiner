// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcResolvedInput(string BindingId, string SlotId, long Length);

// Application retains protocol selection, command-line lowering and dynamic
// marker resolution. These are typed results of that existing owner, never an
// executable path or an arbitrary script supplied by a rule.
internal sealed record IcResolvedProcessor(
    string ProcessorId, string ToolBindingId, ExternalProcessorProtocolPlan? Protocol,
    OverlapPolicy OverlapPolicy,
    V2RuntimeReferenceReplacePostbuildPolicy? Placement = null)
{
    internal IcResolvedManifestInvocation? ManifestInvocation { get; init; }
    internal ImmutableArray<ExternalProcessorWriteRangeSection> WriteSections { get; init; } = [];
    internal ImmutableArray<ExternalProcessorOutputAssertion> Assertions { get; init; } = [];
}

internal sealed record IcRuleCompileRequest(
    ImmutableArray<IcResolvedInput> Inputs,
    ImmutableArray<ExplicitMapping> Mappings,
    ImmutableDictionary<string, IcResolvedProcessor> Processors)
{
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
    internal VendorFooterIntent? FooterIntent { get; init; }
    internal string? RouteId { get; init; }
}

// A pre-integration artifact. It deliberately has no supported/runtime-eligible
// status and no fabricated V2 bundle provenance or source identity/hash.
internal sealed record IcCompiledRulePlan(CompositionPlan Plan, IcNaming Naming)
{
    internal SourceEnvelopeExtent? SourceEnvelope { get; init; }
    internal ImmutableArray<CompiledValidationRequirement> Validations { get; init; } = [];
    internal ImmutableArray<FirmwareArtifactPayload> CapturedReferences { get; init; } = [];
    internal ImmutableDictionary<string, ImmutableArray<CompiledValidationRequirement>> BankValidations { get; init; } = [];
}
