using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class GeneralReplaceV2Registration
{
    internal static IReadOnlyList<SavedRulePublishedParent> GetEarlierPublishedParents(
        string icId,
        string profileId)
    {
        return icId == "NT51926" && profileId == "nt51926-general-replace-dp-single-candidate"
            ? Array.AsReadOnly<SavedRulePublishedParent>(
            [
                new SavedRulePublishedParent(
                    "1.2.1",
                    new SavedRuleParentIdentity(
                        "nt51926-ctrlram-replace-candidate",
                        "1.1.13-tp-svn.1",
                        "241d2059770c4a88c2ec20e582652832e3ea3d0e51a07711a6827707e53b8cfa",
                        "nt51926-general-replace-dp-single-candidate",
                        "0.1.0",
                        "61a14ef72e7e9ea6877ae96610fce1eba1f3f8a16f6657549ce50fc44900a500",
                        "nt51926-ctrlram-replace",
                        "0.7.1",
                        "ee315aa3f713ea0a7ea748bae6f3c8ee9aa60cda7cdf38adeef05cf9943ced0f",
                        "nt51926-general-replace-full-flash-256k")),
            ])
            : [];
    }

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
