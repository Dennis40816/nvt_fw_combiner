// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcResolvedInput(string BindingId, string SlotId, long Length)
{
    internal V2ExplicitMappingInputBinding ToMappingBinding()
    {
        return new V2ExplicitMappingInputBinding(BindingId, SlotId, Length);
    }
}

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

// Trusted caller projection of a successful closed host-catalog lookup, never
// loaded from a rule or saved script. It is admission evidence, not a payload.
internal sealed class IcResolvedManifestInvocation(
    string processorId, string toolBindingId, string toolId, IcToolMetadata tool,
    string inputMode, IEnumerable<string> arguments)
{
    internal string ProcessorId { get; } = processorId;
    internal string ToolBindingId { get; } = toolBindingId;
    internal string ToolId { get; } = toolId;
    internal IcToolMetadata Tool { get; } = tool;
    internal string InputMode { get; } = inputMode;
    internal ImmutableArray<string> Arguments { get; } = [.. arguments];
}

internal sealed record IcRuleCompileRequest(
    ImmutableArray<IcResolvedInput> Inputs,
    ImmutableArray<ExplicitMapping> Mappings,
    ImmutableDictionary<string, IcResolvedProcessor> Processors)
{
    internal byte? OutputFillByte { get; init; }
    internal IcRuntimeReferenceInputs? PreparedReference { get; init; }
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal bool FirmwareVersionEditEnabled { get; init; } = true;
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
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
    internal ImmutableArray<(BankReferencePlanBinding Binding, IcCompiledBankLocal Local)> BankLocals { get; init; } = [];
}

// The caller captures bytes once. Neither this request nor its local slices enter a catalog or cache.
internal sealed record IcBankReplaceCompileRequest(
    IcRuleCompileRequest BaseRequest, FirmwareArtifactPayload Reference,
    IcResolvedInput ReferenceBinding, TopologySelection Topology,
    ImmutableArray<IcBankReplaceRequest> Banks);

internal sealed record IcBankReplaceRequest(
    string BankInstanceId, ImmutableArray<ExplicitMapping> Mappings,
    ImmutableArray<IcResolvedInput> TpSources, IcResolvedProcessor Processor)
{
    internal IcRuntimeReferenceInputs? PreparedReference { get; init; }
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal bool FirmwareVersionEditEnabled { get; init; } = true;
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
    internal IcCompiledBankLocal? PreparedLocal { get; init; }
}

internal sealed record IcCompiledBankLocal(
    IcRuleSelection Selection, IcRuleCompileRequest Request, IcCompiledRulePlan Compiled);
