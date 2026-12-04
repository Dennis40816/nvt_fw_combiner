using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Definition-level bounds used to admit one per-authoring compilation.</summary>
public sealed partial record CanonicalCapabilityCompilationContract
{
    private readonly string[] _allowedMapVariantIds;
    private readonly string[] _semanticBindingIds;
    private readonly string[] _unofferedSelectionGroupMemberSlotIds;

    /// <summary>Creates one immutable generic compiler admission contract.</summary>
    public CanonicalCapabilityCompilationContract(
        string profileId,
        string profileVersion,
        string trustedDefinitionSha256,
        IEnumerable<string> allowedMapVariantIds,
        string compilerSemanticId,
        IEnumerable<string>? semanticBindingIds = null,
        bool allowsLogicalOutput = false, string? declaredLogicalFamilyId = null,
        IEnumerable<string>? unofferedSelectionGroupMemberSlotIds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileVersion);
        ArgumentNullException.ThrowIfNull(trustedDefinitionSha256);
        ArgumentNullException.ThrowIfNull(allowedMapVariantIds);
        ArgumentException.ThrowIfNullOrWhiteSpace(compilerSemanticId);
        if (!CapabilityRouteIdentity.IsSha256(trustedDefinitionSha256))
        {
            throw new ArgumentException(
                "Compilation contracts require an exact lowercase SHA-256 trusted definition.",
                nameof(trustedDefinitionSha256));
        }

        _allowedMapVariantIds =
        [
            .. allowedMapVariantIds
                .Select(value => string.IsNullOrWhiteSpace(value)
                    ? throw new ArgumentException(
                        "Allowed map variants must be non-empty.",
                        nameof(allowedMapVariantIds))
                    : value)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        if (_allowedMapVariantIds.Length == 0)
        {
            throw new ArgumentException(
                "A compilation contract requires at least one map variant.",
                nameof(allowedMapVariantIds));
        }

        _semanticBindingIds =
        [
            .. (semanticBindingIds ?? [])
                .Select(value => string.IsNullOrWhiteSpace(value)
                    ? throw new ArgumentException(
                        "Semantic binding ids must be non-empty.",
                        nameof(semanticBindingIds))
                    : value)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        bool compilerProducesLogicalOutput = StringComparer.Ordinal.Equals(
            compilerSemanticId,
            CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId);
        if (allowsLogicalOutput != compilerProducesLogicalOutput)
        {
            throw new ArgumentException(
                "Logical-output admission must match the reviewed compiler semantic id.",
                nameof(allowsLogicalOutput));
        }

        ProfileId = profileId;
        ProfileVersion = profileVersion;
        TrustedDefinitionSha256 = trustedDefinitionSha256;
        AllowedMapVariantIds = Array.AsReadOnly(_allowedMapVariantIds);
        CompilerSemanticId = compilerSemanticId;
        SemanticBindingIds = Array.AsReadOnly(_semanticBindingIds);
        _unofferedSelectionGroupMemberSlotIds = [.. unofferedSelectionGroupMemberSlotIds ?? []];
        AllowsLogicalOutput = allowsLogicalOutput;
        if (declaredLogicalFamilyId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(declaredLogicalFamilyId);
            if (!allowsLogicalOutput || !_semanticBindingIds.Contains($"family:{declaredLogicalFamilyId}", StringComparer.Ordinal))
            {
                throw new ArgumentException("A declared logical family must be an exact reviewed semantic binding.", nameof(declaredLogicalFamilyId));
            }
        }
        DeclaredLogicalFamilyId = declaredLogicalFamilyId;
    }

    /// <summary>Exact trusted profile selected by this capability.</summary>
    public string ProfileId { get; }

    /// <summary>Exact trusted profile version selected by this capability.</summary>
    public string ProfileVersion { get; }

    /// <summary>Exact trusted bundle/definition identity admitted by this capability.</summary>
    public string TrustedDefinitionSha256 { get; }

    /// <summary>Closed physical-map set, or the logical route's generic axis.</summary>
    public IReadOnlyList<string> AllowedMapVariantIds { get; }

    /// <summary>Reviewed compiler/lowering semantics admitted by this capability.</summary>
    public string CompilerSemanticId { get; }

    /// <summary>Closed definition-level bindings that constrain compilation.</summary>
    public IReadOnlyList<string> SemanticBindingIds { get; }

    /// <summary>Map-bound selection members offered as inputs; all declarations remain semantic bindings.</summary>
    public IReadOnlyList<string> OfferedSelectionGroupMemberSlotIds => Array.AsReadOnly<string>(
        [.. _semanticBindingIds.Except(_unofferedSelectionGroupMemberSlotIds, StringComparer.Ordinal)]);

    /// <summary>Whether the contract admits the closed logical-output compiler context.</summary>
    public bool AllowsLogicalOutput { get; }

    internal bool AdmitsDeclaredMetadataPlan(string memberId, MetadataPlanDefinition plan)
    {
        return plan.SourceIdentity is { } source &&
            StringComparer.Ordinal.Equals(ProfileId, source.ProfileId) &&
            StringComparer.Ordinal.Equals(ProfileVersion, source.ProfileVersion) &&
            StringComparer.Ordinal.Equals(TrustedDefinitionSha256, source.TrustedDefinitionSha256) &&
            plan.Entries.Count != 0 &&
            plan.Entries.All(entry => StringComparer.Ordinal.Equals(memberId, entry.MemberId) &&
                _allowedMapVariantIds.Contains(entry.ImageMap.MapId, StringComparer.Ordinal));
    }

    internal void ValidateCompilation(
        CapabilityRouteIdentity identity,
        CompiledComposition composition,
        MetadataPlanDefinition metadataPlan,
        RuntimeReferenceCompilationProof? runtimeReferenceProof,
        MemoryLayout.MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentNullException.ThrowIfNull(metadataPlan);
        ValidateCompilationSource(composition.V2Details.Provenance);
        MemoryLayout.MemoryLayoutContextMap.ValidateBinding(identity, this, memoryLayoutContext);
        if (memoryLayoutContext is not null && memoryLayoutContext.Map.AddressSpaceId !=
            (composition.V2Details.Provenance.IcIdentity is null
                ? composition.V2Details.Provenance.ResolvedMap.ImageMap.AddressSpaceId
                : (composition.V2Details.Provenance.Context as IPhysicalCompilationContext)?.Geometry.AddressSpaceId))
        {
            throw new ArgumentException("Memory context and compiled CtrlRAM map address spaces must agree.");
        }
        if (!StringComparer.Ordinal.Equals(identity.IcId, composition.V2Details.Provenance.Context.MemberId) ||
            !StringComparer.Ordinal.Equals(identity.WorkflowId, composition.V2Details.ExperienceId) ||
            !StringComparer.Ordinal.Equals(ProfileId, composition.V2Details.ProfileId) ||
            !StringComparer.Ordinal.Equals(ProfileVersion, composition.V2Details.ProfileVersion))
        {
            throw new ArgumentException(
                "Compiled composition identity does not match its canonical capability definition.",
                nameof(composition));
        }

        V2CompilationProvenance provenance = composition.V2Details.Provenance;
        ValidateIcMetadataSource(provenance, metadataPlan);
        if (provenance.Context is IPhysicalCompilationContext { BankReference: { } bankContext } bankPhysical)
        {
            if ((!composition.IsV2BankReplaceCandidate && !composition.IsV2BankReplaceInspection) ||
                !AdmitsBankDefinition(bankContext.DefinitionContentHash) ||
                CompilerSemanticId != CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId ||
                !_allowedMapVariantIds.Contains(bankPhysical.MapId, StringComparer.Ordinal) ||
                runtimeReferenceProof is null)
            {
                throw new ArgumentException("Composite bank compilation requires its own exact definition, map and proof.", nameof(composition));
            }

            if (memoryLayoutContext is not null)
            {
                FirmwareImageMap companion = memoryLayoutContext.Map;
                FirmwareMapGeometry layout = bankPhysical.Geometry;
                FirmwareRegion[] banks = [.. layout.Regions.Where(static region => region.RegionId is "a-bank" or "b-bank")];
                FirmwareRegion[] localCodes = [.. companion.Regions.Where(static region =>
                    region.Owner == FirmwareRegionOwner.Tp && region.Kind == FirmwareRegionKind.Code)];
                bool invalid = companion.CapacityBytes != bankContext.BankCapacityBytes ||
                    banks.Length != 2 || localCodes.Length == 0 || banks.Any(bank =>
                        bank.Range.Length != companion.CapacityBytes || !localCodes.Select(code =>
                            new ByteRange(checked(bank.Range.Start + code.Range.Start), code.Range.Length))
                        .OrderBy(static range => range.Start).SequenceEqual(layout.Regions.Where(region =>
                            region.Owner == FirmwareRegionOwner.Tp && region.Kind == FirmwareRegionKind.Code &&
                            bank.Range.Contains(region.Range)).Select(static region => region.Range).OrderBy(static range => range.Start)));
                if (invalid)
                {
                    throw new ArgumentException("AB memory context must match declared bank capacity and TP code placement.", nameof(memoryLayoutContext));
                }
            }
            ValidateSemanticBindings([.. runtimeReferenceProof.ValidateAndGetSemanticBindings(composition),
                .. memoryLayoutContext?.SemanticBindingIds ?? []], composition, BankSemanticBindings(bankContext.DefinitionContentHash));
            return;
        }
        if (!StringComparer.Ordinal.Equals(
                TrustedDefinitionSha256,
                provenance.DefinitionContentHash))
        {
            throw new ArgumentException(
                "Compiled composition trusted definition does not match its canonical capability definition.",
                nameof(composition));
        }

        V2CompilationContext context = provenance.Context;
        if (context is IPhysicalCompilationContext mapContext)
        {
            string mapId = mapContext.MapId;
            if (!_allowedMapVariantIds.Contains(mapId, StringComparer.Ordinal))
            {
                throw new ArgumentException(
                    "Compiled composition selected a map outside its canonical capability definition.",
                    nameof(composition));
            }

            string expectedSemantic = context.ContractFacts.Kind == V2CompilationContextKind.RuntimeReferenceReplace
                ? CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId
                : CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId;
            if (!StringComparer.Ordinal.Equals(
                    CompilerSemanticId,
                    expectedSemantic))
            {
                throw new ArgumentException(
                    "Compiled composition context does not match its reviewed compiler semantics.",
                    nameof(composition));
            }

            ValidateSemanticBindings(
                expectedSemantic ==
                    CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId
                    ? GetSelectionGroupBindings(composition)
                    : GetRuntimeReferenceBindings(
                        composition,
                        metadataPlan,
                        runtimeReferenceProof).Concat(memoryLayoutContext?.SemanticBindingIds ?? []),
                composition);
            return;
        }

        if (runtimeReferenceProof is not null)
        {
            throw new ArgumentException(
                "Only runtime-reference compilation can retain a runtime-reference proof.",
                nameof(runtimeReferenceProof));
        }

        if (context is not LogicalOutputV2CompilationContext logicalContext ||
            !AllowsLogicalOutput ||
            !StringComparer.Ordinal.Equals(
                CompilerSemanticId,
                CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId) ||
            !_allowedMapVariantIds.Contains("generic", StringComparer.Ordinal))
        {
            throw new ArgumentException(
                "Compiled composition context is outside its canonical capability definition.",
                nameof(composition));
        }

        ValidateSemanticBindings(
            [$"family:{GetLogicalFamilyBinding(logicalContext)}"],
            composition);
    }

    private static IEnumerable<string> GetSelectionGroupBindings(
        CompiledComposition composition)
    {
        return composition.V2Details.InputContract.SelectionGroups
            .SelectMany(static group => group.MemberSlotIds);
    }

    private static IEnumerable<string> GetRuntimeReferenceBindings(
        CompiledComposition composition,
        MetadataPlanDefinition metadataPlan,
        RuntimeReferenceCompilationProof? runtimeReferenceProof)
    {
        string[] processorBindings =
        [
            .. composition.Plan.OrderedOperations
                .Where(static operation =>
                    operation.Kind == CompositionOperationKind.RunExternalProcessor)
                .Select(static operation =>
                    $"postbuild-processor:{operation.ExternalProcessorInvocation!.ProcessorId}"),
        ];
        string[] reportMetadataBindings =
        [
            .. metadataPlan.ReportProjections.Select(static projection =>
                $"report-metadata-slot:{projection.SpaceId}<-{projection.SlotId}"),
            .. metadataPlan.Entries
                .Where(static entry => entry.Purposes.Contains(
                    MetadataReferencePurpose.ReportClassification))
                .Select(static entry =>
                    $"report-metadata-map:{entry.ImageMap.MapId}")
                .Distinct(StringComparer.Ordinal),
        ];
        MetadataPlanSourceIdentity? sourceIdentity =
            reportMetadataBindings.Length == 0
                ? null
                : metadataPlan.SourceIdentity;
        return
        [
            .. processorBindings,
            .. reportMetadataBindings,
            .. sourceIdentity is null
                ? []
                : new[]
                {
                    $"report-metadata-profile:{sourceIdentity.ProfileId}@{sourceIdentity.ProfileVersion}",
                    $"report-metadata-bundle:{sourceIdentity.TrustedDefinitionSha256}",
                },
            .. runtimeReferenceProof?.ValidateAndGetSemanticBindings(
                composition) ?? [],
        ];
    }

    private void ValidateSemanticBindings(
        IEnumerable<string> actualBindings,
        CompiledComposition composition,
        string[]? expectedBindings = null)
    {
        ArgumentNullException.ThrowIfNull(actualBindings);
        if (composition.V2Details.Provenance.IcIdentity is { } source &&
            _semanticBindingIds.Any(static binding => binding.StartsWith(RuntimeSourceTreeBindingPrefix, StringComparison.Ordinal)))
        {
            actualBindings = actualBindings.Append(RuntimeSourceTreeBinding(source.Tree));
        }
        string[] normalized =
        [
            .. actualBindings
                .Select(value => string.IsNullOrWhiteSpace(value)
                    ? throw new ArgumentException(
                        "Compilation semantic bindings must be non-empty.",
                        nameof(composition))
                    : value)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
        string[] expected = expectedBindings ?? _semanticBindingIds;
        if (!normalized.SequenceEqual(expected, StringComparer.Ordinal))
        {
            throw new ArgumentException(
                "Compiled semantic bindings do not match their reviewed capability definition " +
                $"(expected [{string.Join(", ", expected)}], " +
                $"actual [{string.Join(", ", normalized)}]).",
                nameof(composition));
        }
    }

    internal static CanonicalCapabilityCompilationContract FromCompiled(
        CapabilityRouteIdentity identity,
        CompiledComposition composition)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(composition);
        if (composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null })
        {
            throw new ArgumentException("Bank Replace requires an explicit composite definition and proof contract.", nameof(composition));
        }
        string mapId = composition.V2Details.Provenance.Context is
            IPhysicalCompilationContext mapContext
                ? mapContext.MapId
                : identity.MapVariant;
        string validatedMapId = StringComparer.Ordinal.Equals(identity.MapVariant, mapId)
            ? mapId
            : throw new ArgumentException(
                "A fixed compiled capability route must name its exact resolved map. " +
                "Variant-set routes require an explicit compilation contract.",
                nameof(identity));

        return new CanonicalCapabilityCompilationContract(
            composition.V2Details.ProfileId,
            composition.V2Details.ProfileVersion,
            composition.V2Details.Provenance.DefinitionContentHash,
            [validatedMapId],
            composition.V2Details.Provenance.Context switch
            {
                IPhysicalCompilationContext when composition.V2Details.Provenance.Context.ContractFacts.Kind ==
                    V2CompilationContextKind.RuntimeReferenceReplace =>
                    CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId,
                LogicalOutputV2CompilationContext =>
                    CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
                _ => CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            },
            composition.V2Details.InputContract.SelectionGroups
                .SelectMany(static group => group.MemberSlotIds),
            allowsLogicalOutput:
                composition.V2Details.Provenance.Context is
                    LogicalOutputV2CompilationContext)
        {
            IcSourceTree = composition.V2Details.Provenance.IcIdentity?.Tree,
        };
    }
}
