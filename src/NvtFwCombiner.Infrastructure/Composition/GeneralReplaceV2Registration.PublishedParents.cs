using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class GeneralReplaceV2Registration
{
    private Lazy<SavedRuleV2GeneralReplaceExactParent> CreateExactParent(
        IReadOnlyList<SavedRulePublishedParent>? earlierPublishedParents)
    {
        SavedRulePublishedParent[] earlier = [.. earlierPublishedParents ?? []];

        // Resolve at first use: one invalid General Replace bundle must not stop the registry of every other IC.
        return new Lazy<SavedRuleV2GeneralReplaceExactParent>(() =>
        {
            SavedRuleV2GeneralReplaceExactParent exact = Bundle.GetGeneralReplaceExactParent(ProfileId);
            SavedRuleParentTrust trust = new(exact.Admission.ParentBinding, earlier);
            return exact with
            {
                Admission = exact.Admission with { EarlierPublishedParents = trust.EarlierPublishedParents },
            };
        });
    }
}
