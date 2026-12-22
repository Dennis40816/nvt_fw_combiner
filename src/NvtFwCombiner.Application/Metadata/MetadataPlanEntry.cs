using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using ResolvedFirmwareImageMap =
    NvtFwCombiner.Domain.Firmware.FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>
/// One profile binding that references canonical map, metadata-set, structure,
/// and field definitions without copying their firmware semantics.
/// </summary>
public sealed class MetadataPlanEntry
{
    /// <summary>Creates one legacy field-only metadata plan entry.</summary>
    public MetadataPlanEntry(
        string bindingId,
        string spaceId,
        string slotId,
        FirmwareFamilyResolutionDefinition familyDefinition,
        ResolvedFirmwareImageMap resolvedMap,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding,
        FirmwareMetadataStructure structureDefinition,
        IEnumerable<string> fieldIds,
        IEnumerable<MetadataReferencePurpose> purposes)
        : this(
            bindingId,
            spaceId,
            slotId,
            familyDefinition,
            resolvedMap,
            metadataSetBinding,
            structureDefinition,
            CreateFieldTargets(fieldIds),
            purposes,
            [])
    {
    }

    /// <summary>Creates one checked typed reference-only metadata plan entry.</summary>
    public MetadataPlanEntry(
        string bindingId,
        string spaceId,
        string slotId,
        FirmwareFamilyResolutionDefinition familyDefinition,
        ResolvedFirmwareImageMap resolvedMap,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding,
        FirmwareMetadataStructure structureDefinition,
        IEnumerable<FirmwareMetadataReferenceTarget> targetReferences,
        IEnumerable<MetadataReferencePurpose> purposes,
        IEnumerable<string> evidenceRefs)
        : this(bindingId, spaceId, slotId, familyDefinition,
            (resolvedMap ?? throw new ArgumentNullException(nameof(resolvedMap))).ImageMap,
            resolvedMap.MemberId, resolvedMap, null, null, metadataSetBinding,
            structureDefinition, targetReferences, purposes, evidenceRefs)
    {
    }

    /// <summary>Creates an inspection-only entry from the exact selected view binding, without target overrides.</summary>
    public MetadataPlanEntry(
        CanonicalFullImageMetadataContext context,
        FirmwareFullImageMetadataBinding binding,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding)
        : this((binding ?? throw new ArgumentNullException(nameof(binding))).BindingId,
            binding.Structure.ArtifactBindingId, binding.Structure.ArtifactBindingId,
            (context ?? throw new ArgumentNullException(nameof(context))).Family,
            context.View.ImageMap, context.MemberId, null, context, binding,
            metadataSetBinding, binding.Structure, binding.TargetReferences,
            [MetadataReferencePurpose.Inspection], binding.EvidenceRefs)
    {
        if (!context.View.MetadataBindings.Any(candidate => ReferenceEquals(candidate, binding)))
        {
            throw new ArgumentException("Metadata entries require the exact selected view binding.", nameof(binding));
        }
    }

    private MetadataPlanEntry(
        string bindingId, string spaceId, string slotId,
        FirmwareFamilyResolutionDefinition? familyDefinition,
        FirmwareImageMap imageMap, string memberId,
        ResolvedFirmwareImageMap? resolvedMap,
        CanonicalFullImageMetadataContext? fullImageContext,
        FirmwareFullImageMetadataBinding? fullImageBinding,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding,
        FirmwareMetadataStructure structureDefinition,
        IEnumerable<FirmwareMetadataReferenceTarget> targetReferences,
        IEnumerable<MetadataReferencePurpose> purposes,
        IEnumerable<string> evidenceRefs,
        IcPhysicalMapCompilationContext? icContext = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        if (icContext is null)
        {
            ArgumentNullException.ThrowIfNull(familyDefinition);
        }
        ArgumentNullException.ThrowIfNull(metadataSetBinding);
        ArgumentNullException.ThrowIfNull(structureDefinition);
        ArgumentNullException.ThrowIfNull(targetReferences);
        ArgumentNullException.ThrowIfNull(purposes);
        ArgumentNullException.ThrowIfNull(evidenceRefs);

        if (icContext is null)
        {
            FirmwareFamilyResolutionDefinition family = familyDefinition ?? throw new ArgumentNullException(nameof(familyDefinition));
            if (!family.ImageMaps.Any(map => ReferenceEquals(map, imageMap)) ||
                !family.TryResolveStructure(imageMap.MapId, structureDefinition.StructureId,
                    out FirmwareMetadataStructure? selectedStructure) ||
                !ReferenceEquals(selectedStructure, structureDefinition))
            {
                throw new ArgumentException(
                    "Metadata plan structures must be selected by the exact resolved family map.", nameof(structureDefinition));
            }
        }

        if (!imageMap.MetadataSetBindings.Any(binding =>
                ReferenceEquals(binding, metadataSetBinding)) ||
            !metadataSetBinding.Value.Structures.Any(structure =>
                ReferenceEquals(structure, structureDefinition)) ||
            !StringComparer.Ordinal.Equals(
                metadataSetBinding.EffectiveKey.MemberId,
                memberId) ||
            !StringComparer.Ordinal.Equals(
                metadataSetBinding.EffectiveKey.MapId,
                imageMap.MapId))
        {
            throw new ArgumentException(
                "Metadata plan entries must retain the exact applicable map fact binding.",
                nameof(metadataSetBinding));
        }

        if (!StringComparer.Ordinal.Equals(
                structureDefinition.ArtifactBindingId,
                spaceId))
        {
            throw new ArgumentException(
                "Metadata plan space must match the canonical structure artifact binding.",
                nameof(spaceId));
        }

        FirmwareMetadataReferenceTarget[] targetReferenceSnapshot = [.. targetReferences];
        if (targetReferenceSnapshot.Length == 0 ||
            targetReferenceSnapshot.Any(static target => target is null) ||
            targetReferenceSnapshot.Distinct().Count() != targetReferenceSnapshot.Length)
        {
            throw new ArgumentException(
                "Metadata plan target references must be nonempty and unique.",
                nameof(targetReferences));
        }

        if (targetReferenceSnapshot.Any(target =>
                !structureDefinition.Definition.ContainsReferenceTarget(target)))
        {
            throw new ArgumentException(
                "Metadata plan targets must reference the canonical structure definition.",
                nameof(targetReferences));
        }

        Array.Sort(targetReferenceSnapshot, CompareTargets);
        FieldIds = Array.AsReadOnly(
        [
            .. targetReferenceSnapshot
                .Where(static target =>
                    target.Kind == FirmwareMetadataReferenceTargetKind.Field)
                .Select(static target => target.TargetId),
        ]);
        MetadataReferencePurpose[] purposeSnapshot = [.. purposes];
        if (purposeSnapshot.Length == 0 ||
            purposeSnapshot.Any(static purpose => !Enum.IsDefined(purpose)) ||
            purposeSnapshot.Distinct().Count() != purposeSnapshot.Length)
        {
            throw new ArgumentException(
                "Metadata plan purposes must be defined and unique.",
                nameof(purposes));
        }

        Array.Sort(purposeSnapshot);
        string[] evidenceReferenceSnapshot = [.. evidenceRefs];
        if (evidenceReferenceSnapshot.Any(string.IsNullOrWhiteSpace) ||
            evidenceReferenceSnapshot.Distinct(StringComparer.Ordinal).Count() !=
                evidenceReferenceSnapshot.Length)
        {
            throw new ArgumentException(
                "Metadata plan evidence references must be nonblank and unique.",
                nameof(evidenceRefs));
        }

        Array.Sort(evidenceReferenceSnapshot, StringComparer.Ordinal);
        BindingId = bindingId;
        SpaceId = spaceId;
        SlotId = slotId;
        FamilySource = familyDefinition;
        IcContext = icContext;
        ProfileMap = resolvedMap;
        ImageMap = imageMap;
        MemberId = memberId;
        FullImageContext = fullImageContext;
        FullImageBinding = fullImageBinding;
        MetadataSetBinding = metadataSetBinding;
        StructureDefinition = structureDefinition;
        TargetReferences = Array.AsReadOnly(targetReferenceSnapshot);
        Purposes = Array.AsReadOnly(purposeSnapshot);
        EvidenceRefs = Array.AsReadOnly(evidenceReferenceSnapshot);
    }

    /// <summary>Stable profile binding identity.</summary>
    public string BindingId { get; }

    /// <summary>Exact input artifact instance/address-space reference.</summary>
    public string SpaceId { get; }

    /// <summary>Authoring slot that supplies the referenced artifact instance.</summary>
    public string SlotId { get; }

    /// <summary>Canonical family definition reference.</summary>
    public FirmwareFamilyResolutionDefinition FamilyDefinition => FamilySource ??
        throw new CompilationContextRefusalException(
            "compilation.context.family-required", "IC metadata has no firmware family identity.");

    private FirmwareFamilyResolutionDefinition? FamilySource { get; }

    /// <summary>Exact canonical map resolution reference.</summary>
    public ResolvedFirmwareImageMap ResolvedMap => ProfileMap ?? RefuseFamilyMapRead();

    private ResolvedFirmwareImageMap? ProfileMap { get; }

    /// <summary>Canonical map shared by profile and full-image metadata plans.</summary>
    public FirmwareImageMap ImageMap { get; }

    /// <summary>Exact canonical member shared by profile and full-image plans.</summary>
    public string MemberId { get; }

    /// <summary>Checked full-image context, or null for an accepted profile plan.</summary>
    public CanonicalFullImageMetadataContext? FullImageContext { get; }

    /// <summary>Exact selected view binding, or null for a profile binding.</summary>
    public FirmwareFullImageMetadataBinding? FullImageBinding { get; }

    /// <summary>Applicable canonical metadata-set binding reference.</summary>
    public FirmwareMapFactBinding<FirmwareMetadataSet> MetadataSetBinding { get; }

    /// <summary>Canonical structure definition reference.</summary>
    public FirmwareMetadataStructure StructureDefinition { get; }

    /// <summary>Selected canonical span/field/series/group references.</summary>
    public IReadOnlyList<FirmwareMetadataReferenceTarget> TargetReferences { get; }

    /// <summary>Legacy field-only projection derived from typed targets.</summary>
    public IReadOnlyList<string> FieldIds { get; }

    /// <summary>Selected read-only consumer purposes.</summary>
    public IReadOnlyList<MetadataReferencePurpose> Purposes { get; }

    /// <summary>Evidence supporting the typed target references.</summary>
    public IReadOnlyList<string> EvidenceRefs { get; }

    private ResolvedFirmwareImageMap RefuseFamilyMapRead()
    {
        if (IcContext is not null)
        {
            throw new CompilationContextRefusalException(
                "compilation.context.family-required", "IC metadata has no firmware family map resolution.");
        }
        throw new InvalidOperationException("A full-image metadata view carries no execution map resolution.");
    }

    private static FirmwareMetadataReferenceTarget[] CreateFieldTargets(
        IEnumerable<string> fieldIds)
    {
        ArgumentNullException.ThrowIfNull(fieldIds);
        return
        [
            .. fieldIds.Select(static fieldId =>
                new FirmwareMetadataReferenceTarget(
                    FirmwareMetadataReferenceTargetKind.Field,
                    fieldId)),
        ];
    }

    private static int CompareTargets(
        FirmwareMetadataReferenceTarget left,
        FirmwareMetadataReferenceTarget right)
    {
        int kind = left.Kind.CompareTo(right.Kind);
        return kind != 0
            ? kind
            : StringComparer.Ordinal.Compare(left.TargetId, right.TargetId);
    }

    /// <summary>Creates a source-bound IC entry using the exact declared map and metadata-set binding.</summary>
    public static MetadataPlanEntry ForIcContext(string bindingId, string spaceId, string slotId,
        IcPhysicalMapCompilationContext context, FirmwareImageMap imageMap,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding,
        FirmwareMetadataStructure structureDefinition,
        IEnumerable<FirmwareMetadataReferenceTarget> targetReferences,
        IEnumerable<MetadataReferencePurpose> purposes, IEnumerable<string> evidenceRefs,
        MetadataPlanSourceIdentity sourceIdentity)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sourceIdentity);
        return sourceIdentity.IcIdentity != context.IcIdentity
            ? throw new ArgumentException("IC metadata must retain the producer's exact source snapshot.", nameof(sourceIdentity))
            : new MetadataPlanEntry(bindingId, spaceId, slotId, null, RequireIcMap(context, imageMap),
                context.MemberId, null, null, null, metadataSetBinding, structureDefinition,
                targetReferences, purposes, evidenceRefs, context);
    }

    /// <summary>Exact physical IC context; absent for family-backed entries.</summary>
    public IcPhysicalMapCompilationContext? IcContext { get; }

    internal string ModeId => IcContext?.ModeId ?? ResolvedMap.ModeId;
    internal TopologySelection? TopologySelection => IcContext?.TopologySelection ?? ProfileMap?.TopologySelection;

    internal bool HasSameSource(MetadataPlanEntry other)
    {
        return ReferenceEquals(FamilySource, other.FamilySource) &&
            ReferenceEquals(ProfileMap, other.ProfileMap) && ReferenceEquals(IcContext, other.IcContext);
    }

    internal bool MatchesCompilationContext(IPhysicalCompilationContext context)
    {
        return context is MapBoundV2CompilationContext legacy
            ? ReferenceEquals(ProfileMap, legacy.ResolvedMap)
            : ReferenceEquals(IcContext, context);
    }

    internal bool MatchesClassificationContext(IPhysicalCompilationContext context)
    {
        return context is MapBoundV2CompilationContext legacy
            ? ImageMap.MapId == legacy.MapId && MemberId == legacy.MemberId &&
                legacy.MatchesFamilyContentHash(FamilyDefinition.FamilyContentHash) &&
                ResolvedMap.ResolutionFingerprint == legacy.ResolvedMap.ResolutionFingerprint
            : ReferenceEquals(IcContext, context);
    }

    /// <summary>
    /// Creates the inputs that read this entry from one capture of its own space. An IC entry carries
    /// the exact topology of its compiled map, which the physical resolver verifies. A family-backed
    /// entry requests none.
    /// </summary>
    internal FirmwareMapResolutionInputs CreateSourceInputs(ReadOnlyMemory<byte> image)
    {
        return new FirmwareMapResolutionInputs(MemberId, ModeId, ImageMap.CapacityBytes,
            IcContext?.TopologySelection, [new FirmwareArtifactPayload(SpaceId, image.Span)]);
    }

    internal FirmwareMetadataStructureResolution ResolveStructure(FirmwareMapResolutionInputs inputs)
    {
        return ResolveStructures([StructureDefinition], inputs)[0];
    }

    internal IReadOnlyList<FirmwareMetadataStructureResolution> ResolveStructures(
        IEnumerable<FirmwareMetadataStructure> structures, FirmwareMapResolutionInputs inputs)
    {
        return IcContext is null
            ? FamilyDefinition.ResolveMetadataStructures(ImageMap.MapId,
                structures.Select(static structure => structure.StructureId), inputs)
            : FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructures(ImageMap, structures, inputs);
    }

    private static FirmwareImageMap RequireIcMap(IcPhysicalMapCompilationContext context, FirmwareImageMap imageMap)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(imageMap);
        FirmwareMapGeometry geometry = context.Geometry;
        if (!ReferenceEquals(context.MetadataMap, imageMap) ||
            !imageMap.Applicability.MemberIds.Contains(context.MemberId, StringComparer.Ordinal) ||
            !imageMap.Applicability.ModeIds.Contains(context.ModeId, StringComparer.Ordinal) ||
            context.TopologyRequirement != imageMap.Applicability.TopologyRequirement ||
            !imageMap.Applicability.TopologyRequirement.Matches(context.TopologySelection) ||
            context.MapId != imageMap.MapId || geometry.CapacityBytes != imageMap.CapacityBytes ||
            geometry.AddressSpaceId != imageMap.AddressSpaceId || geometry.Regions.Count != imageMap.Regions.Count ||
            !geometry.Regions.SequenceEqual(imageMap.Regions))
        {
            throw new ArgumentException("IC metadata must retain the exact compiled physical map.", nameof(imageMap));
        }
        FirmwareFamilyResolutionDefinition.ValidatePhysicalMetadataMap(imageMap);
        return imageMap;
    }
}
