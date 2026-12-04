// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Immutable bundle or IC provenance retained by the canonical compiled composition.</summary>
public sealed partial class V2CompilationProvenance
{
    private readonly CompiledValidationRequirement[] _validationRequirements;
    private readonly FirmwareMapFactBinding<FirmwareCapabilityFact>[] _requiredCapabilities;

    internal V2CompilationProvenance(
        ProfileBundleIdentity bundle,
        ProfileBundleEntryIdentity profileEntry,
        V2CompilationContext context,
        CompiledProfilePromotion promotion,
        IEnumerable<string> profileEvidenceRefs,
        IEnumerable<CompiledValidationRequirement> validationRequirements,
        IEnumerable<FirmwareMapFactBinding<FirmwareCapabilityFact>> requiredCapabilities)
        : this(bundle ?? throw new ArgumentNullException(nameof(bundle)),
            profileEntry ?? throw new ArgumentNullException(nameof(profileEntry)), null, context, promotion, profileEvidenceRefs,
            validationRequirements, requiredCapabilities)
    {
    }

    private V2CompilationProvenance(
        ProfileBundleIdentity? bundle, ProfileBundleEntryIdentity? profileEntry,
        IcCompilationIdentity? icIdentity, V2CompilationContext context,
        CompiledProfilePromotion promotion, IEnumerable<string> profileEvidenceRefs,
        IEnumerable<CompiledValidationRequirement> validationRequirements,
        IEnumerable<FirmwareMapFactBinding<FirmwareCapabilityFact>> requiredCapabilities)
    {
        if ((icIdentity is null && (bundle is null || profileEntry is null)) ||
            (icIdentity is not null && (bundle is not null || profileEntry is not null)))
        {
            throw new ArgumentException("Provenance requires exactly one complete source identity.");
        }
        IcIdentity = icIdentity;
        ArgumentNullException.ThrowIfNull(context);
        if (context.IcIdentity != icIdentity)
        {
            throw new ArgumentException("Context and provenance source identities must agree.", nameof(context));
        }
        ArgumentNullException.ThrowIfNull(promotion);
        string[] profileEvidenceRefsSnapshot = ImmutableStringSnapshot.Create(
            profileEvidenceRefs,
            nameof(profileEvidenceRefs),
            "Identifiers must be non-empty values.",
            "Identifiers must be non-empty values.",
            "Identifiers must be ordinally unique.");
        _validationRequirements = ImmutableReferenceSnapshot.CreateUnique(
            validationRequirements,
            static requirement => requirement.RuleId,
            "Validation requirements must be non-null with ordinally unique rule ids.",
            "Validation requirements must be non-null with ordinally unique rule ids.",
            StringComparer.Ordinal);

        Array.Sort(_validationRequirements, static (left, right) =>
        {
            int stage = left.Stage.CompareTo(right.Stage);
            return stage != 0
                ? stage
                : StringComparer.Ordinal.Compare(left.RuleId, right.RuleId);
        });

        _requiredCapabilities = ImmutableReferenceSnapshot.CreateUnique(
            requiredCapabilities,
            static binding => binding.Value.CapabilityId,
            "Required capability admissions must be non-null with ordinally unique capability ids.",
            "Required capability admissions must be non-null with ordinally unique capability ids.",
            StringComparer.Ordinal);

        Array.Sort(_requiredCapabilities, static (left, right) => StringComparer.Ordinal.Compare(
            left.Value.CapabilityId,
            right.Value.CapabilityId));
        foreach (FirmwareMapFactBinding<FirmwareCapabilityFact> binding in _requiredCapabilities)
        {
            DomainInvariant.Reject(
                context is not MapBoundV2CompilationContext mapContext ||
                binding.Value.State != FirmwareCapabilityState.ConfirmedPresent ||
                !StringComparer.Ordinal.Equals(binding.EffectiveKey.MemberId, mapContext.ResolvedMap.MemberId) ||
                !StringComparer.Ordinal.Equals(binding.EffectiveKey.MapId, mapContext.ResolvedMap.ImageMap.MapId) ||
                binding.Applicability.Evaluate(mapContext.ResolvedMap) != FirmwareApplicabilityResult.Match,
                "Required capability admissions must apply to the compiled resolved map.",
                nameof(requiredCapabilities));
        }

        DomainInvariant.Reject(
            context is LogicalOutputV2CompilationContext &&
            (_validationRequirements.Length != 0 || _requiredCapabilities.Length != 0),
            "Logical-output provenance cannot claim physical validation or capability admissions.",
            nameof(context));

        // An IC context holds no bundle identity. The getters reject that read.
        Bundle = bundle;
        ProfileEntry = profileEntry;
        Context = context;
        Promotion = promotion;
        ProfileEvidenceRefs = Array.AsReadOnly(profileEvidenceRefsSnapshot);
        ValidationRequirements = Array.AsReadOnly(_validationRequirements);
        RequiredCapabilities = Array.AsReadOnly(_requiredCapabilities);
    }

    /// <summary>Trusted bundle-root identity recorded by the compiler.</summary>
    public ProfileBundleIdentity Bundle => field ??
        throw new InvalidOperationException("IC provenance has no profile bundle.");

    /// <summary>Composite identity when Bundle/ProfileEntry identify the real layout source rather than the whole definition.</summary>
    public BankReferenceReplaceDefinition? BankReplaceDefinition =>
        (Context as RuntimeReferenceBankReplaceV2CompilationContext)?.Definition;

    /// <summary>Exact allowlisted composition-profile entry identity.</summary>
    public ProfileBundleEntryIdentity ProfileEntry => field ??
        throw new InvalidOperationException("IC provenance has no bundle entry.");

    /// <summary>Closed physical-map or logical-output context established by the Profiles compiler.</summary>
    public V2CompilationContext Context { get; }

    /// <summary>Physical facts, preserving the V2 refusal for logical-output provenance.</summary>
    public IPhysicalCompilationContext PhysicalContext => Context is IPhysicalCompilationContext physical
        ? physical : IcIdentity is not null
            ? throw new CompilationContextRefusalException("compilation.context.physical-required",
                "IC logical output has no physical compilation context.")
            : throw new InvalidOperationException("Logical-output provenance does not contain a resolved firmware image map.");

    /// <summary>Resolver-owned physical map; contexts without a retained resolution are refused.</summary>
    public FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap ResolvedMap => RetainedResolvedMap ??
        throw new InvalidOperationException("Logical-output provenance does not contain a resolved firmware image map.");

    /// <summary>The retained resolver-owned map. Null for a context that keeps none, such as a static IC context.</summary>
    public FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? RetainedResolvedMap => Context switch
    {
        MapBoundV2CompilationContext mapContext => mapContext.ResolvedMap,
        IcPhysicalMapCompilationContext physical => physical.ResolvedMap,
        _ => null,
    };

    /// <summary>Profile-owned promotion stage and blockers.</summary>
    public CompiledProfilePromotion Promotion { get; }

    /// <summary>Profile evidence references consumed by compilation.</summary>
    public IReadOnlyList<string> ProfileEvidenceRefs { get; }

    /// <summary>Complete closed validation stages retained for future runtime admission.</summary>
    public IReadOnlyList<CompiledValidationRequirement> ValidationRequirements { get; }

    internal IReadOnlyList<FirmwareMapFactBinding<FirmwareCapabilityFact>> RequiredCapabilities { get; }
}
