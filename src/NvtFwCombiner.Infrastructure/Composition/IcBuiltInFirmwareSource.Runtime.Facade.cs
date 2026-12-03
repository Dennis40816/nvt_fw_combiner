// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileBankReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcBankReplaceCompileRequest request,
        CompiledComposition? declaredLayout = null)
    {
        return _compilation.CompileBankReplace(identity, declaration, request, declaredLayout);
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileLogicalOutput(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, V2LogicalOutputCompileRequest request)
    {
        return _compilation.CompileLogicalOutput(identity, declaration, request);
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileGeneralReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long? requestedMapCapacity,
        IReadOnlyList<AddressSpace> sources, IReadOnlyList<ExplicitMapping> mappings)
    {
        return _compilation.CompileGeneralReplace(identity, declaration, requestedMapCapacity, sources, mappings);
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileRuntimeReferenceReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration,
        IReadOnlyList<FirmwareArtifactPayload> capturedReferences, V2RuntimeReferenceReplaceCompileRequest request,
        TopologySelection? topology = null)
    {
        return _compilation.CompileRuntimeReferenceReplace(identity, declaration, capturedReferences, request, topology);
    }

    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileDynamicRequest(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request,
        TopologySelection? topology = null, ImmutableDictionary<string, IcFactValue>? runtimeFacts = null, byte? fillByte = null,
        IReadOnlyList<FirmwareArtifactPayload>? capturedArtifacts = null)
    {
        return _compilation.CompileDynamicRequest(identity, declaration, request, topology, runtimeFacts, fillByte, capturedArtifacts);
    }

    internal BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext> ReadRuntimePhysicalContext(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null)
    {
        return _compilation.ReadRuntimePhysicalContext(identity, declaration, topologySelection, sourceEnvelope);
    }

    internal BuiltInFirmwareSourceResult<IcCompilationIdentity> ReadRuntimeIdentity(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration)
    {
        return _compilation.ReadRuntimeIdentity(identity, declaration);
    }

    internal BuiltInFirmwareSourceResult<IcCompiledRulePlan> CompileRuntimePlan(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request)
    {
        return _compilation.CompileRuntimePlan(identity, declaration, request);
    }
}
