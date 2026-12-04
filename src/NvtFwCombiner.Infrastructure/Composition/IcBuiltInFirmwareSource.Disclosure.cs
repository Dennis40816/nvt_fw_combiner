// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>
        ReadDisclosureNumberChoices()
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>
                .Refused(refused.Refusal);
        }
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcDisclosurePostbuildEnvelope[] envelopes = [.. catalog.Ics.Values
            .Select(static ic => ic.DisclosurePostbuild).OfType<IcDisclosurePostbuildEnvelope>()];
        if (envelopes.Length != 1)
        {
            return Missing<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>(
                "Disclosure.NumberChoiceDeclarations.PostbuildEnvelope");
        }
        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles;
        try
        {
            profiles = BuiltInPostbuildProfileCatalog.Load(Encoding.UTF8.GetBytes(envelopes[0].DocumentJson),
                envelopes[0].SourceContentHash);
        }
        catch (InvalidDataException)
        {
            return Missing<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>(
                "Disclosure.NumberChoiceDeclarations.PostbuildEnvelope");
        }
        Dictionary<string, IReadOnlyList<CapabilityNumberChoice>> choices = new(StringComparer.Ordinal);
        foreach (string icId in DisclosureIcIds())
        {
            IcDisclosureDeclaration? declaration = DisclosureDeclaration(icId);
            if (declaration?.NumberProfileIds is not { } ids ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            {
                return Missing<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>(
                    $"Disclosure.NumberChoiceDeclarations[{icId}]");
            }
            LegacyCombinerPostbuildProfile[] selected = [.. profiles.Where(profile =>
                ids.Contains(profile.ProcessorId, StringComparer.Ordinal))];
            if (selected.Length != ids.Length || selected.Any(profile => profile.IcId != icId) ||
                profiles.Any(profile => profile.IcId == icId && !ids.Contains(profile.ProcessorId, StringComparer.Ordinal)))
            {
                return Missing<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>(
                    $"Disclosure.NumberChoiceDeclarations[{icId}]");
            }
            choices.Add(icId, IcNumberChoicePolicy.GetNumberSelectionChoices(selected));
        }
        return new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>
            .Available(choices.ToImmutableDictionary(StringComparer.Ordinal));
    }

    internal BuiltInFirmwareSourceResult<ImmutableArray<string>> ReadDisclosureDpPerspectiveIcs()
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<ImmutableArray<string>>.Refused(refused.Refusal);
        }
        ImmutableArray<string>.Builder ids = ImmutableArray.CreateBuilder<string>();
        foreach (string icId in DisclosureIcIds())
        {
            if (DisclosureDeclaration(icId)?.DpPerspective is not { } perspective)
            {
                return Missing<ImmutableArray<string>>($"Disclosure.DpPerspectiveDeclaration[{icId}]");
            }
            if (perspective)
            {
                ids.Add(icId);
            }
        }
        return new BuiltInFirmwareSourceResult<ImmutableArray<string>>.Available(ids.ToImmutable());
    }

    internal BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>> ReadDisclosureFamilies(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>>.Refused(refused.Refusal);
        }
        FirmwareFamilyResolutionDefinition[] families = [.. projected.Require()
            .Where(static item => item.Declaration.DisclosureProvider)
            .Select(static item => item.Family)];
        try
        {
            Dictionary<string, CapabilityFamilySummary> summaries = new(StringComparer.Ordinal);
            CapabilityRouteIdentity[] identities = [.. definitions.Select(static definition => definition.Identity)
                .Concat(dynamicDefinitions.Select(static definition => definition.Identity))];
            foreach (string icId in DisclosureIcIds())
            {
                BuiltInFirmwareSourceResult<IReadOnlyList<FirmwareFamilyResolutionDefinition>> standard =
                    Publication.ReadStandardDisclosureFamilies(icId, identities);
                if (standard is BuiltInFirmwareSourceResult<IReadOnlyList<FirmwareFamilyResolutionDefinition>>.Refused standardRefused)
                {
                    return new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>>.Refused(standardRefused.Refusal);
                }
                summaries.Add(icId, CanonicalCapabilityDisclosureInventory.CreateFamilySummary(icId,
                    [.. families, .. standard.Require()]));
            }
            return new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>>.Available(
                summaries.ToImmutableDictionary(StringComparer.Ordinal));
        }
        catch (InvalidDataException)
        {
            return Missing<IReadOnlyDictionary<string, CapabilityFamilySummary>>("Disclosure.FamilyDeclarations");
        }
    }

    private BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure> CreateDeclaredDisclosure(
        IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>> numberChoices =
            ReadDisclosureNumberChoices();
        if (numberChoices is BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>.Refused numbersRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused(numbersRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<ImmutableArray<string>> perspective = ReadDisclosureDpPerspectiveIcs();
        if (perspective is BuiltInFirmwareSourceResult<ImmutableArray<string>>.Refused perspectiveRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused(perspectiveRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>> families =
            ReadDisclosureFamilies(definitions, dynamicDefinitions);
        if (families is BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, CapabilityFamilySummary>>.Refused familyRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused(familyRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityProfileSummary>>> profiles =
            ReadDisclosureProfileSummaries(definitions, dynamicDefinitions);
        return profiles is BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityProfileSummary>>>.Refused profilesRefused
            ? new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused(profilesRefused.Refusal)
            : new BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Available(new(
                profiles.Require(), numberChoices.Require(), families.Require(), perspective.Require()));
    }

    private BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityProfileSummary>>>
        ReadDisclosureProfileSummaries(IReadOnlyList<CanonicalCapabilityDefinition> definitions,
            IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        Dictionary<string, List<CapabilityProfileSummary>> profiles = new(StringComparer.Ordinal)
        {
            [ExperienceIds.StandardMerge] = [],
            [ExperienceIds.AbMerge] = [],
        };
        List<BuiltInFirmwareMetadataItemRefusal> missing = [];
        foreach (string icId in DisclosureIcIds())
        {
            IcDisclosureDeclaration? declaration = DisclosureDeclaration(icId);
            HashSet<(string WorkflowId, string ProfileId)> publishedProfiles = [.. _catalog.Value.Require().PublishedRoutes
                .Where(route => route.Publication.Axes.IcId == icId &&
                    (route.Publication.Axes.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge))
                .SelectMany(static route => route.Profiles.Select(profile => (route.Publication.Axes.WorkflowId, profile.ProfileId)))];
            if (declaration?.Summaries is not { } summaries || publishedProfiles.Count == 0 ||
                summaries.Length != publishedProfiles.Count ||
                !publishedProfiles.SetEquals(summaries.Select(static summary => (summary.WorkflowId, summary.ProfileId))))
            {
                missing.Add(new(icId, ["Disclosure.ProfileSummaryDeclarations"]));
                continue;
            }
            List<string> missingFacts = [];
            foreach (IcDisclosureSummaryReference reference in summaries)
            {
                BuiltInFirmwareSourceResult<CapabilityProfileSummary> projected = ReadDeclaredSummary(icId, reference, definitions, dynamicDefinitions);
                if (projected is BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Refused refused)
                {
                    missingFacts.Add(refused.Refusal.Fact);
                }
                else
                {
                    profiles[reference.WorkflowId].Add(projected.Require());
                }
            }
            if (missingFacts.Count != 0)
            {
                missing.Add(new(icId, [.. missingFacts.Distinct(StringComparer.Ordinal)]));
            }
        }
        return missing.Count != 0
            ? RefuseMetadata<IReadOnlyDictionary<string, IReadOnlyList<CapabilityProfileSummary>>>("Disclosure.CompleteInventory", [.. missing])
            : new BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityProfileSummary>>>.Available(
                profiles.ToImmutableDictionary(static pair => pair.Key,
                    static pair => (IReadOnlyList<CapabilityProfileSummary>)pair.Value.AsReadOnly(), StringComparer.Ordinal));
    }

    internal BuiltInFirmwareSourceResult<CapabilityProfileSummary> ReadDeclaredSummary(
        string icId, IcDisclosureSummaryReference reference, IReadOnlyList<CanonicalCapabilityDefinition> definitions,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute? route = catalog.PublishedRoutes.FirstOrDefault(candidate =>
            candidate.RouteId == reference.RouteId && candidate.Publication.Axes.IcId == icId &&
            candidate.Publication.Axes.WorkflowId == reference.WorkflowId &&
            candidate.Profiles.Any(profile => profile.ProfileId == reference.ProfileId));
        IcRuleSelection[] selections = route is null ? [] : [.. route.Publication.Selections
            .Where(selection => selection.BindingId == reference.SelectionId)
            .Select(selection => IcRuleSelector.Select(catalog, icId, selection.BindingId, selection.Facts))
            .OfType<IcFileResult<IcRuleSelection>.Success>().Select(static candidate => candidate.Value)
            .Where(static candidate => IcContractProjector.MatchesMapInputSelection(candidate, null, out _))];
        if (route is null || selections.Length != 1 || reference.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge))
        {
            return Missing<CapabilityProfileSummary>("Disclosure.ProfileSummaryDeclarations");
        }
        IcRuleSelection selectedRule = selections[0];
        BuiltInIcTreeCapture capture = _capture.Value.Capture
            ?? throw new InvalidOperationException("An admitted catalog must retain its capture.");
        IcFileResult<IcCompilationIdentity> identity = IcContractProjector.ProjectIdentity(selectedRule, icId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        if (identity is not IcFileResult<IcCompilationIdentity>.Success expected)
        {
            return Missing<CapabilityProfileSummary>("Disclosure.SummaryCompilation");
        }
        CanonicalCapabilityDefinition[] products = [.. definitions.Where(definition =>
            definition.Identity.RouteId == reference.RouteId &&
            definition.CompiledComposition.V2Details.ProfileId == reference.ProfileId &&
            route.Profiles.Any(profile => profile.ProfileId == reference.ProfileId &&
                profile.ProfileVersion == definition.CompiledComposition.V2Details.ProfileVersion) &&
            definition.CompiledComposition.V2Details.Provenance.Context.IcIdentity == expected.Value)];
        return CompleteDeclaredSummary(icId, reference, route, selectedRule, expected.Value, products, dynamicDefinitions);
    }

    private string[] DisclosureIcIds()
    {
        return [.. _catalog.Value.Require().Ics.Values.SelectMany(static ic => ic.IcIds)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private IcDisclosureDeclaration? DisclosureDeclaration(string icId)
    {
        IcDisclosureDeclaration[] declarations = [.. _catalog.Value.Require().Ics.Values
            .SelectMany(static ic => ic.Disclosure).Where(item => item.IcId == icId)];
        return declarations.Length == 1 ? declarations[0] : null;
    }
}
