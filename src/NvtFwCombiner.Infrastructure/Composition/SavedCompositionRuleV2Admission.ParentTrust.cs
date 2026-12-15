using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record SavedRuleV2GeneralMergeAdmissionContext
{
    internal SavedRuleParentTrust ParentTrust => new(ParentBinding, []);
}
