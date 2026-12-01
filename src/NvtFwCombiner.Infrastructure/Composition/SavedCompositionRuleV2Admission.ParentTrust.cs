using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record SavedRuleV2GeneralMergeAdmissionContext
{
    internal SavedRuleParentTrust ParentTrust => new(ParentBinding, []);
}

internal sealed partial record SavedRuleV2GeneralReplaceAdmissionContext
{
    internal IReadOnlyList<SavedRulePublishedParent> EarlierPublishedParents { get; init; } = [];

    internal SavedRuleParentTrust ParentTrust => new(ParentBinding, EarlierPublishedParents);
}
