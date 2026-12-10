// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

// Temporary migration seam; the production factory selects IC.
// The next migration moves the named production consumers in BuiltInFirmwareSourceBoundaryTests.V2Reads
// to the IC owner. Delete V2 only after that migration; prune its internal/declaration entries with deletion.
internal partial interface IBuiltInFirmwareSource : IBuiltInProfileAdmissionStatus
{
    BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings();

    // IC defers admission to the required catalog load; legacy diagnostic sources retain their factory.
    BuiltInFirmwareCatalogBindings CreateDeferredCatalogBindings()
    {
        return CreateCatalogBindings().Require();
    }

    BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler();

    BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily();

    BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus();

    BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        BuiltInGeneralMergeContractRequest request);
}

// Only bindings: Application retains catalog loading, cancellation, publication and LKG.
internal sealed record BuiltInFirmwareCatalogBindings(
    Func<CanonicalCapabilityPolicySnapshot> LoadPolicy,
    Func<CapabilityRouteIdentity, bool> IsDynamicRoute,
    Func<CapabilityRouteIdentity, CanonicalCompiledRoute> ResolveCompiledRoute,
    Func<Func<CapabilityRouteIdentity, CanonicalDynamicRoute>> CreateDynamicRouteResolver,
    Func<IReadOnlyList<CanonicalCapabilityDefinition>, IReadOnlyList<CanonicalDynamicCapabilityDefinition>,
        CanonicalCapabilityDisclosure> LoadDisclosure,
    Func<IReadOnlyList<MetadataPlanDefinition>> LoadFullImageMetadataPlans,
    Action<CancellationToken> PreloadDependencies);

internal sealed partial record BuiltInGeneralMergeContractRequest(
    string IcId, GeneralMergeOutputInitializer Initializer,
    ImmutableArray<AddressSpace> Sources, ImmutableArray<ExplicitMapping> Mappings);

// Complete values of the covered components, never a compilation or an admission.
// Naming and provenance are deliberately absent until their owners can project them.
internal sealed record BuiltInGeneralMergeContractComponents(
    CompiledInputContract InputContract,
    CompiledRegionAccessContract RegionAccessContract,
    CompositionContextFacts Context,
    FirmwareMapGeometry? MemoryGeometry);

// The exact reference-length issue and the complete compiler-declared set of accepted lengths it names.
// A refusal carries none when that set is incomplete, for example on a route with a reference envelope.
internal sealed record BuiltInReferenceLengthRefusal(CompositionIssue Issue, ImmutableArray<long> AllowedLengths);

internal enum BuiltInFirmwareSourceRefusalKind
{
    MissingFact,
    CaptureRejected,
    SelectionRejected,
    CompilationRejected,
    ProjectionRejected,
}

internal sealed partial record BuiltInFirmwareSourceRefusal(
    BuiltInFirmwareSourceRefusalKind Kind, string Fact,
    IcFileError? IcError = null, BuiltInIcTreeRefusal? CaptureRefusal = null)
{
    internal ImmutableArray<CompositionIssue> CompilationIssues { get; init; } = [];
    internal IcCatalogIssue? CatalogIssue { get; init; }
    internal BuiltInReferenceLengthRefusal? ReferenceLength { get; init; }
}

internal abstract record BuiltInFirmwareSourceResult<T>
{
    private BuiltInFirmwareSourceResult() { }

    internal sealed record Available(T Value) : BuiltInFirmwareSourceResult<T>;

    internal sealed record Refused(BuiltInFirmwareSourceRefusal Refusal) : BuiltInFirmwareSourceResult<T>;

    internal ImmutableArray<CompositionIssue> GetIssues()
    {
        return this is Refused refused
            ? refused.Refusal.CompilationIssues.IsEmpty
                ? [new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable,
                    $"{refused.Refusal.Kind}: {refused.Refusal.Fact}" +
                    (refused.Refusal.PlanBindingRefusal is { } pin
                        ? $"; {pin.Kind}; expected={pin.Expected}; actual={pin.Actual}" : string.Empty))]
                : refused.Refusal.CompilationIssues
            : [];
    }

    // Composition-root invariant only. Diagnostic/test callers retain the typed refusal.
    // A refusal never selects another source.
    internal T Require()
    {
        return this switch
        {
            Available available => available.Value,
            Refused refused => throw new InvalidDataException(
                $"Built-in firmware source refused {refused.Refusal.Fact}: {refused.Refusal.Kind}."),
            _ => throw new InvalidOperationException("Unknown built-in firmware source result."),
        };
    }
}
