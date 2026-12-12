// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcPublishedRouteAdmission
{
    internal static IcRuleCatalog Bind(
        IcRuleCatalog catalog, ImmutableDictionary<string, YamlMapping> documents)
    {
        ImmutableArray<IcPublishedRoute>.Builder routes = ImmutableArray.CreateBuilder<IcPublishedRoute>();
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<IcCatalogRouteAxes> axesSeen = [];
        foreach (YamlNode node in documents.Where(static pair => pair.Key.StartsWith("catalog/", StringComparison.Ordinal))
            .OrderBy(static pair => pair.Key, StringComparer.Ordinal).SelectMany(static pair => Items(pair.Value, "routes")))
        {
            string id = Text(node, "route-id");
            IcCatalogRouteAxes axes = new(Text(node, "ic"), Text(node, "workflow"),
                Text(node, "ic-count-variant"), Text(node, "map-variant"));
            if (!ids.Add(id) || !axesSeen.Add(axes))
            {
                throw Error(node, IcFileErrorCode.DuplicateId, id);
            }

            ImmutableArray<IcCatalogSelectionDeclaration> selections = [.. Items(node, "selections").Select(selection =>
            {
                ImmutableDictionary<string, IcFactValue> facts = Map(Required(selection, "facts")).Entries
                    .ToImmutableDictionary(static entry => entry.Key.Text, static entry => IcRuleBinder.Fact(entry.Value), StringComparer.Ordinal);
                IcCatalogSelectionDeclaration declaration = new(Text(selection, "file"), Text(selection, "binding"),
                    Text(selection, "layout"), Text(selection, "plan"), facts)
                {
                    V2PlanFingerprint = Text(selection, "v2-plan-fingerprint"),
                };
                IcRuleSelection selected = Value(IcRuleSelector.Select(catalog, axes.IcId, declaration.BindingId, facts));
                return selected.Ic.SourcePath != declaration.SourcePath || selected.Layout.Id != declaration.LayoutId ||
                    selected.Plan.Id != declaration.PlanId || selected.Binding.RuleId != Text(selection, "rule") ||
                    selected.Plan.Kind != axes.WorkflowId
                    ? throw Error(selection, IcFileErrorCode.InvalidField, id)
                    : declaration with { Facts = IcRuleSelector.RequestDefaults(catalog, declaration).SetItems(facts) };
            })];
            IcCatalogRoutePublication publication = new(axes, selections);
            IcCatalogProjectionResult projection = IcCatalogProjector.Project(catalog, [publication]);
            if (!projection.Succeeded)
            {
                throw Error(node, IcFileErrorCode.InvalidField, id);
            }
            ImmutableArray<string> discriminators = Strings(node, "discriminator-facts");
            if (discriminators.Any(fact => selections.All(selection => !selection.Facts.ContainsKey(fact))) ||
                (selections.Length == 1 && !discriminators.IsEmpty) ||
                (!discriminators.IsEmpty && selections.Select(selection => string.Join("\n",
                    discriminators.Select(fact => selection.Facts.TryGetValue(fact, out IcFactValue? value)
                        ? value.ToString() : "absent"))).Distinct(StringComparer.Ordinal).Count() != selections.Length))
            {
                throw Error(node, IcFileErrorCode.InvalidField, "discriminator-facts");
            }
            ImmutableArray<IcPublishedProfile> profiles = [.. Items(node, "profiles").Select(ReadPublishedProfile)];
            if (profiles.Select(static profile => profile.ProfileId).Distinct(StringComparer.Ordinal).Count() != profiles.Length)
            {
                throw Error(node, IcFileErrorCode.DuplicateId, "profiles");
            }
            routes.Add(new IcPublishedRoute(id, publication, profiles,
                [.. Strings(node, "request-facts").Concat(selections.SelectMany(selection =>
                    IcRuleSelector.RequestDefaults(catalog, selection).Keys)).Distinct(StringComparer.Ordinal)], discriminators)
            {
                DynamicPublication = IcContractProjector.ReadDynamicPublication(node),
            });
        }
        return catalog with
        {
            PublishedRoutes = routes.ToImmutable(),
            Ics = IcFileTreeLoader.BindFeatures(catalog.Ics, documents),
        };
    }

    private static IcPublishedProfile ReadPublishedProfile(YamlNode node)
    {
        YamlNode promotion = Required(node, "promotion");
        IcPublishedProfile profile = new(Text(node, "profile-id"), Text(node, "profile-version"),
            new IcPublishedPromotion(Text(promotion, "stage"), [.. Items(promotion, "blockers").Select(blocker =>
                new IcPublishedBlocker(Text(blocker, "blocker-id"), Text(blocker, "kind"), Text(blocker, "reason"),
                    Strings(blocker, "evidence-refs")))]), [.. Strings(node, "evidence-refs").Order(StringComparer.Ordinal)])
        {
            IcNumberInputMode = IcContractProjector.ReadPublishedNumberInputMode(node),
            SourceEnvelopeScope = OptionalText(node, "source-envelope-scope"),
            Ab = Optional(node, "ab") is { } ab && Optional(ab, "fully-symmetric") is { } symmetry
                ? new AbCodeDefinition(Boolean(symmetry)) : null,
            StaticTrace = ReadStaticTrace(node),
            MetadataPlan = Optional(node, "metadata-plan") is { } metadata
                ? [.. Items(metadata).Select(ReadMetadataBinding)] : default,
        };
        return (profile.Promotion.Stage == "supported" && !profile.Promotion.Blockers.IsEmpty) ||
            profile.Promotion.Blockers.Select(static blocker => blocker.BlockerId).Distinct(StringComparer.Ordinal).Count() != profile.Promotion.Blockers.Length
            ? throw Error(promotion, IcFileErrorCode.InvalidField, "promotion.blockers") : profile;
    }
}
