// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves full-value comparison notices mutations in every requested property class.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Every product property class participates in the same comparer used by the compatibility report.</summary>
    [Theory]
    [InlineData("route")]
    [InlineData("ic")]
    [InlineData("workflow")]
    [InlineData("ic-count")]
    [InlineData("map")]
    [InlineData("options")]
    [InlineData("preferred")]
    [InlineData("fallback")]
    [InlineData("input-slots")]
    [InlineData("general-capacity")]
    [InlineData("fill")]
    [InlineData("support")]
    [InlineData("promotion")]
    [InlineData("blockers")]
    [InlineData("family")]
    [InlineData("aliases")]
    [InlineData("capability-bindings")]
    [InlineData("ab-format-policy")]
    [InlineData("profile-summary")]
    [InlineData("report-identity")]
    [InlineData("naming")]
    [InlineData("compilation-contract")]
    public void ComparerDetectsEachProductPropertyClass(string property)
    {
        IcCatalogProductBaseline original = fixture.Baseline;
        IcCatalogProductBaseline changed = ChangeProduct(property, original);

        bool equal = IcCatalogCompatibilityComparison.SameValue(original, changed);

        Assert.False(equal);
    }

    /// <summary>Source declaration identity, layout, input, settings, defaults and conditions also participate.</summary>
    [Theory]
    [InlineData("document")]
    [InlineData("binding")]
    [InlineData("rule")]
    [InlineData("plan")]
    [InlineData("layout")]
    [InlineData("input")]
    [InlineData("setting-default")]
    [InlineData("setting-values")]
    [InlineData("selection-facts")]
    [InlineData("variant-condition")]
    [InlineData("naming")]
    public void ComparerDetectsEachIcPropertyClass(string property)
    {
        IcCatalogProjection original = Project();
        IcCatalogRouteFacts route = original.Routes.First(static route => route.Selections[0].Options.Length != 0);
        IcCatalogSelectedFacts selection = route.Selections[0];
        IcCatalogSelectedFacts changed = ChangeSelection(property, selection);

        bool equal = IcCatalogCompatibilityComparison.SameValue(selection, changed);

        Assert.False(equal);
    }

    /// <summary>Pinning a missing declaration cannot hide a subsequent change to its retained product value.</summary>
    [Fact]
    public void PinValuesAreComparedWithoutConvertingThemToPasses()
    {
        IcCatalogProjection projection = Project();
        IcCatalogCompatibilityReport report = IcCatalogCompatibilityComparison.Compare(fixture.Baseline, projection,
            IcCatalogPolicyProjection.Join(projection, fixture.Policy));
        IcCatalogCompatibilityPin original = report.Pins.First(static pin => pin.Path == "/defaults/preferred-ic");
        IcCatalogCompatibilityPin changed = original with { ProductValue = "NT00000" };

        Assert.False(IcCatalogCompatibilityComparison.SameValue(original, changed));
        Assert.False(report.CanSwitch);
    }

    /// <summary>Input ordering is part of a full value comparison, rather than unordered equivalence.</summary>
    [Fact]
    public void ReorderedInputSlotsAreDetected()
    {
        IcCatalogProductProfile original = fixture.Baseline.Routes.SelectMany(static route => route.Profiles)
            .First(static profile => profile.Inputs.Length > 1);
        IcCatalogProductProfile changed = original with { Inputs = [.. original.Inputs.Reverse()] };

        Assert.False(IcCatalogCompatibilityComparison.SameValue(original, changed));
    }

    /// <summary>Choice ordering remains visible even when the explicit default does not change.</summary>
    [Fact]
    public void ReorderedChoicesAreDetected()
    {
        IcCatalogOption original = new(IcCatalogOptionScope.Setting, "banks", "choice", IcFactValue.String("both"), ["a", "b", "both"], null, null);
        IcCatalogOption changed = original with { Values = ["b", "a", "both"] };

        Assert.False(IcCatalogCompatibilityComparison.SameValue(original, changed));
    }

    private static IcCatalogProductBaseline ChangeProduct(string property, IcCatalogProductBaseline original)
    {
        IcCatalogProductIc ic = original.Ics[0];
        return property switch
        {
            "options" => original with { Defaults = original.Defaults with { BankOptions = new AbCtrlRamDraftState(AbCtrlRamBankSelection.A) } },
            "preferred" => original with { Defaults = original.Defaults with { PreferredIc = "NT00000" } },
            "fallback" => original with { Defaults = original.Defaults with { FallbackIc = "NT00000" } },
            "fill" => original with { Defaults = original.Defaults with { GeneralFillByte = 1 } },
            "general-capacity" => original with
            {
                Ics = original.Ics.SetItem(0, ic with
                {
                    GeneralInitialValue = new IcCatalogGeneralInitialValue(new GeneralMergeOutputInitializer(ic.GeneralInitialValue.Initializer!.Capacity + 1), null),
                }),
            },
            "family" => original with { Ics = original.Ics.SetItem(0, ic with { Family = ic.Family with { Scope = "Changed sharing scope." } }) },
            "profile-summary" => original with
            {
                Ics = original.Ics.SetItem(0, ic with
                {
                    ProfileSummaries = ic.ProfileSummaries.SetItem(0, ic.ProfileSummaries[0] with { DefaultOutputFileName = "changed.bin" }),
                }),
            },
            "blockers" => ChangeBlockers(original),
            "aliases" or "capability-bindings" or "ab-format-policy" => ChangeFamily(property, original),
            _ => original with { Routes = original.Routes.SetItem(0, ChangeRoute(property, original.Routes[0])) },
        };
    }

    private static IcCatalogProductRoute ChangeRoute(string property, IcCatalogProductRoute route)
    {
        switch (property)
        {
            case "route":
            case "map":
                return route with { Identity = new CapabilityRouteIdentity(route.Identity.IcId, route.Identity.WorkflowId, route.Identity.IcCountVariant, "changed-map") };
            case "ic":
                return route with { Identity = new CapabilityRouteIdentity("NT00000", route.Identity.WorkflowId, route.Identity.IcCountVariant, route.Identity.MapVariant) };
            case "workflow":
                return route with { Identity = new CapabilityRouteIdentity(route.Identity.IcId, "changed-workflow", route.Identity.IcCountVariant, route.Identity.MapVariant) };
            case "ic-count":
                return route with { Identity = new CapabilityRouteIdentity(route.Identity.IcId, route.Identity.WorkflowId, "changed-count", route.Identity.MapVariant) };
            case "input-slots":
            case "promotion":
            case "naming":
                return route with { Profiles = route.Profiles.SetItem(0, ChangeProfile(property, route.Profiles[0])) };
            case "support":
                PinnedCapabilityDecision<CapabilityPublicationStatus> decision = route.Support.Publication;
                return route with
                {
                    Support = Support(route.Support, new PinnedCapabilityDecision<CapabilityPublicationStatus>(
                        decision.DecisionId, decision.RouteId, decision.CapabilityFingerprint,
                        decision.Value == CapabilityPublicationStatus.Internal ? CapabilityPublicationStatus.Candidate : CapabilityPublicationStatus.Internal,
                        decision.SourceReference)),
                };
            case "report-identity":
                return route with { ReportIdentities = route.ReportIdentities.SetItem(0, route.ReportIdentities[0] with { ProfileVersion = "9.9.9" }) };
            case "compilation-contract":
                CanonicalCapabilityCompilationContract contract = route.CompilationContract;
                return route with
                {
                    CompilationContract = new CanonicalCapabilityCompilationContract(contract.ProfileId,
                        contract.ProfileVersion, contract.TrustedDefinitionSha256, ["changed-map"], contract.CompilerSemanticId,
                        contract.SemanticBindingIds, contract.AllowsLogicalOutput),
                };
            default:
                throw new InvalidOperationException("Unknown product mutation.");
        }
    }

    private static IcCatalogProductProfile ChangeProfile(string property, IcCatalogProductProfile profile)
    {
        return property switch
        {
            "input-slots" => profile with
            {
                Inputs = profile.Inputs.SetItem(0, profile.Inputs[0] with { SlotId = "changed-slot", Required = !profile.Inputs[0].Required }),
            },
            "promotion" => profile with
            {
                Promotion = new CompiledProfilePromotion(
                    profile.Promotion.Stage == CompiledProfilePromotionStage.Known ? CompiledProfilePromotionStage.MapResolvable : CompiledProfilePromotionStage.Known,
                    profile.Promotion.Blockers),
            },
            "naming" => profile with
            {
                Naming = new CompiledOutputNamingRequirement(profile.Naming.FileNameTemplate,
                    !profile.Naming.AllowOverride, profile.Naming.InvalidCharacterPolicy,
                    profile.Naming.TokenRequirements.Select(static token => token.TokenId),
                    profile.Naming.RuleId, profile.Naming.OutputArtifactType,
                    profile.Naming.RuleId is null ? null : profile.Naming.TokenRequirements),
            },
            _ => throw new InvalidOperationException("Unknown profile mutation."),
        };
    }

    private static IcCatalogProductBaseline ChangeBlockers(IcCatalogProductBaseline original)
    {
        IcCatalogProductRoute route = original.Routes.First(static route => route.Profiles.Any(static profile => profile.Promotion.Blockers.Count != 0));
        IcCatalogProductProfile profile = route.Profiles.First(static profile => profile.Promotion.Blockers.Count != 0);
        CompiledProfilePromotionBlocker first = profile.Promotion.Blockers[0];
        CompiledProfilePromotionBlocker[] blockers = [.. profile.Promotion.Blockers.Select(blocker => blocker.BlockerId == first.BlockerId
            ? new CompiledProfilePromotionBlocker(blocker.BlockerId, blocker.Kind, blocker.Reason + " Changed.", blocker.EvidenceRefs)
            : blocker)];
        IcCatalogProductProfile changedProfile = profile with { Promotion = new CompiledProfilePromotion(profile.Promotion.Stage, blockers) };
        IcCatalogProductRoute changedRoute = route with { Profiles = route.Profiles.SetItem(route.Profiles.IndexOf(profile), changedProfile) };
        return original with { Routes = original.Routes.SetItem(original.Routes.IndexOf(route), changedRoute) };
    }

    private static IcCatalogProductBaseline ChangeFamily(string property, IcCatalogProductBaseline original)
    {
        IcCatalogProductFamily family = original.Families.First(family => property switch
        {
            "aliases" => !family.Relationships.IsEmpty,
            "capability-bindings" => !family.Maps.IsEmpty,
            "ab-format-policy" => family.AbFormatPolicy is not null,
            _ => false,
        });
        if (property == "aliases")
        {
            FirmwareFamilyRelationship relationship = family.Relationships[0];
            FirmwareFamilyRelationship changed = relationship is SharedFactRelationship shared
                ? new SharedFactRelationship(shared.RelationshipId, shared.Role, shared.MemberIds, shared.ApplicableMaps,
                    shared.SharedFactReferences, "Changed scope reason.", shared.EvidenceRefs)
                : new PerfectFamilyRelationship(relationship.RelationshipId, relationship.MemberIds, "Changed alias reason.", relationship.EvidenceRefs);
            family = family with { Relationships = family.Relationships.SetItem(0, changed) };
        }
        else if (property == "capability-bindings")
        {
            FirmwareImageMap map = family.Maps[0];
            FirmwareCapabilityFact changed = new("synthetic-fact", "synthetic-capability", FirmwareCapabilityState.Unknown,
                "Synthetic negative-comparison fact.", ["synthetic-evidence"]);
            FirmwareMapFactKey key = new(map.Applicability.MemberIds[0], map.MapId, FirmwareFactKind.Capability, changed.CanonicalFactId);
            family = family with
            {
                CapabilityBindings = family.CapabilityBindings.Add(
                    new FirmwareMapFactBinding<FirmwareCapabilityFact>(FirmwareFactApplicability.FromMap(map.Applicability),
                        new FirmwareFactProvenance(key, changed, []))),
            };
        }
        else
        {
            FirmwareAbFormatPolicy policy = family.AbFormatPolicy!;
            family = family with
            {
                AbFormatPolicy = new FirmwareAbFormatPolicy(policy.ScopeId, policy.CommonFormatId,
                    "Changed Common label.", policy.Formats, policy.PrimaryBindings, policy.Variants),
            };
        }

        int index = original.Families.IndexOf(original.Families.First(candidate => candidate.FamilyId == family.FamilyId && candidate.Version == family.Version && candidate.ContentHash == family.ContentHash));
        return original with { Families = original.Families.SetItem(index, family) };
    }

    private static CanonicalSupportMatrixRow Support(CanonicalSupportMatrixRow original, PinnedCapabilityDecision<CapabilityPublicationStatus> publication)
    {
        return new CanonicalSupportMatrixRow(original.Identity, original.CapabilityFingerprint, original.Authoring,
            publication, original.Evidence, original.ExecutionState, original.Blockers);
    }

    private static IcCatalogSelectedFacts ChangeSelection(string property, IcCatalogSelectedFacts original)
    {
        return property switch
        {
            "document" => original with { Identity = original.Identity with { Document = original.Identity.Document with { SourcePath = "ic/changed.yaml" } } },
            "binding" => original with { Identity = original.Identity with { BindingId = "changed-binding" } },
            "rule" => original with { Identity = original.Identity with { RuleId = "changed-rule" } },
            "plan" => original with { Plan = original.Plan with { Kind = "changed-kind" } },
            "layout" => original with { Layout = original.Layout with { Size = new IcExtent(1, null, null) } },
            "input" => original with { Inputs = original.Inputs.SetItem(0, original.Inputs[0] with { Required = !original.Inputs[0].Required }) },
            "setting-default" => original with { Options = original.Options.SetItem(0, original.Options[0] with { Default = IcFactValue.String("changed-default") }) },
            "setting-values" => original with { Options = original.Options.SetItem(0, original.Options[0] with { Values = ["changed-choice"] }) },
            "selection-facts" => original with { SelectionFacts = original.SelectionFacts.SetItem("ic-count", IcFactValue.Integer(99)) },
            "variant-condition" => original with { VariantConditions = [new IcWhen([new WhenCondition<IcFactValue>.Absent("changed-fact", new SourceMark(1, 1))])] },
            "naming" => original with { Naming = original.Naming with { Template = "changed.bin" } },
            _ => throw new InvalidOperationException("Unknown IC mutation."),
        };
    }
}
