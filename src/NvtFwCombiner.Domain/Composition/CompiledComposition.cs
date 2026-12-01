namespace NvtFwCombiner.Domain.Composition;

/// <summary>Atomic compiler output containing one checked plan, execution eligibility and run identity.</summary>
public sealed partial class CompiledComposition
{
    private CompiledComposition(
        CompositionPlan plan,
        V2CompiledCompositionDetails details,
        CompiledCompositionEligibility eligibility)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(details);

        Plan = plan;
        Eligibility = eligibility;
        V2Details = details;
        CompilationFingerprint = CalculateCompilationFingerprint(this);
    }

    private CompiledComposition(
        CompiledComposition source,
        string capabilityFingerprint)
    {
        Plan = source.Plan;
        Eligibility = source.Eligibility;
        V2Details = source.V2Details;
        CapabilityFingerprint = capabilityFingerprint;
        CompilationFingerprint = CalculateCompilationFingerprint(this);
    }

    /// <summary>The sole validated byte-execution plan.</summary>
    public CompositionPlan Plan { get; }

    /// <summary>Execution eligibility established by the compiler authority.</summary>
    public CompiledCompositionEligibility Eligibility { get; }

    /// <summary>Closed local AB Replace candidate; parent support never certifies this new route.</summary>
    public bool IsV2BankReplaceCandidate => Eligibility == CompiledCompositionEligibility.V2PlanCompiled &&
        HasCheckedBankReplacePlan;

    /// <summary>A checked bank plan restricted to input inspection, with no candidate execution admission.</summary>
    public bool IsV2BankReplaceInspection => Eligibility == CompiledCompositionEligibility.InputInspectionOnly &&
        HasCheckedBankReplacePlan;

    private bool HasCheckedBankReplacePlan =>
        V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } bank } &&
        ReferenceEquals(Plan, bank.CheckedPlan) && V2Details.CompositionKind == CompositionKind.Replace &&
        V2Details.ExperienceId == ExperienceIds.CtrlRamReplace &&
        (V2Details.Provenance.Context is not RuntimeReferenceBankReplaceV2CompilationContext legacy ||
            (V2Details.ProfileId == legacy.Definition.DefinitionId && V2Details.ProfileVersion == legacy.Definition.Version)) &&
        V2Details.Provenance.Promotion.Stage == CompiledProfilePromotionStage.ExecutableCandidate &&
        V2Details.Provenance.Promotion.Blockers.Any(static blocker => blocker.Kind == CompiledProfilePromotionBlockerKind.Golden) &&
        V2Details.Provenance.Promotion.Blockers.Any(static blocker => blocker.Kind == CompiledProfilePromotionBlockerKind.HumanReview) &&
        V2Details.Provenance.Promotion.Blockers.All(static blocker =>
            blocker.Kind is CompiledProfilePromotionBlockerKind.Golden or CompiledProfilePromotionBlockerKind.HumanReview);

    /// <summary>
    /// Whether this profile-bundle candidate is the deliberately narrow AB Code
    /// function-open route: executable product behavior with only golden or
    /// firmware-owner certification debt remaining.
    /// </summary>
    public bool IsV2AbFunctionOpenCandidate =>
        Eligibility == CompiledCompositionEligibility.V2PlanCompiled &&
        V2Details.Provenance.Promotion.Stage == CompiledProfilePromotionStage.ExecutableCandidate &&
        V2Details.Provenance.Context.ContractFacts.Kind == V2CompilationContextKind.ResolvedMap &&
        V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: null } &&
        V2Details.CompositionKind == CompositionKind.Merge &&
        V2Details.OutputNamingRequirement.RendererKind == CompiledOutputNameRendererKind.AbCodeV1 &&
        V2Details.Provenance.Promotion.Blockers.Count != 0 &&
        V2Details.Provenance.Promotion.Blockers.All(static blocker =>
            blocker.Kind is CompiledProfilePromotionBlockerKind.Golden or
                CompiledProfilePromotionBlockerKind.HumanReview);

    /// <summary>
    /// Whether this profile-bundle candidate is the deliberately narrow Standard
    /// Merge candidate: a normal FlashCode route that is executable as an
    /// unverified candidate while only map, golden or firmware-owner
    /// certification debt remains.
    /// </summary>
    public bool IsV2StandardMergeOpenCandidate =>
        Eligibility == CompiledCompositionEligibility.V2PlanCompiled &&
        V2Details.Provenance.Promotion.Stage == CompiledProfilePromotionStage.ExecutableCandidate &&
        V2Details.Provenance.Context.ContractFacts.Kind == V2CompilationContextKind.ResolvedMap &&
        V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: null } &&
        V2Details.CompositionKind == CompositionKind.Merge &&
        V2Details.ExperienceId == ExperienceIds.StandardMerge &&
        V2Details.OutputNamingRequirement.RendererKind == CompiledOutputNameRendererKind.NormalFlashCodeV1 &&
        V2Details.Provenance.Promotion.Blockers.Any(static blocker =>
            blocker.Kind == CompiledProfilePromotionBlockerKind.Golden) &&
        V2Details.Provenance.Promotion.Blockers.Any(static blocker =>
            blocker.Kind == CompiledProfilePromotionBlockerKind.HumanReview) &&
        V2Details.Provenance.Promotion.Blockers.All(static blocker =>
            blocker.Kind is CompiledProfilePromotionBlockerKind.Map or
                CompiledProfilePromotionBlockerKind.Golden or
                CompiledProfilePromotionBlockerKind.HumanReview);

    /// <summary>
    /// Whether this trusted V2 artifact is an AB Merge route executable by the
    /// current runtime, either as the narrow function-open candidate or as a
    /// fully supported profile.
    /// </summary>
    public bool IsV2AbMergeRuntimeRoute =>
        (Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable ||
         IsV2AbFunctionOpenCandidate) &&
        V2Details.Provenance.Context.ContractFacts.Kind == V2CompilationContextKind.ResolvedMap &&
        V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: null } &&
        V2Details.CompositionKind == CompositionKind.Merge &&
        V2Details.OutputNamingRequirement.RendererKind == CompiledOutputNameRendererKind.AbCodeV1;

    /// <summary>Paired trusted profile-bundle provenance and compiled requirements.</summary>
    public V2CompiledCompositionDetails V2Details { get; }

    /// <summary>Canonical lowercase SHA-256 over the complete compiled policy and plan.</summary>
    public string CompilationFingerprint { get; }

    /// <summary>Reviewed capability definition chained into this canonical compilation; null before catalog binding.</summary>
    public string? CapabilityFingerprint { get; }

    /// <summary>Irreversibly restricts this checked plan to input inspection with a distinct compilation identity.</summary>
    public CompiledComposition RestrictToInputInspection()
    {
        CompiledComposition restricted = new(Plan, V2Details, CompiledCompositionEligibility.InputInspectionOnly);
        return CapabilityFingerprint is { } fingerprint
            ? restricted.BindCapabilityFingerprint(fingerprint)
            : restricted;
    }

    /// <summary>Returns the immutable canonical artifact whose compilation identity references one reviewed capability.</summary>
    public CompiledComposition BindCapabilityFingerprint(
        string capabilityFingerprint)
    {
        string acceptedFingerprint = CanonicalSha256.Require(
            capabilityFingerprint,
            nameof(capabilityFingerprint));

        return CapabilityFingerprint is not null
            ? StringComparer.Ordinal.Equals(
                    CapabilityFingerprint,
                    acceptedFingerprint)
                ? this
                : throw new InvalidOperationException(
                    "A compiled composition cannot be rebound to another capability definition.")
            : new CompiledComposition(this, acceptedFingerprint);
    }

    /// <summary>Creates a complete but non-executable profile-bundle-v2 plan artifact.</summary>
    internal static CompiledComposition CreateV2(
        CompositionPlan plan,
        V2CompiledCompositionDetails details)
    {
        return new CompiledComposition(plan, details, CompiledCompositionEligibility.V2PlanCompiled);
    }

    /// <summary>Creates a trusted profile-bundle-v2 artifact admitted to the current closed runtime subset.</summary>
    internal static CompiledComposition CreateV2RuntimeExecutable(
        CompositionPlan plan,
        V2CompiledCompositionDetails details)
    {
        return new CompiledComposition(plan, details, CompiledCompositionEligibility.V2RuntimeExecutable);
    }
}
