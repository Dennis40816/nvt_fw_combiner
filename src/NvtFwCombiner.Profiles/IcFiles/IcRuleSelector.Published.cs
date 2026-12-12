// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    // Both the staged runtime entry and the existing host use this request-fact policy.
    internal static IcFileResult<IcRuleSelection> SelectPublished(
        IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration,
        ImmutableDictionary<string, IcFactValue> requestFacts)
    {
        if (requestFacts.Keys.Any(key => !route.RequestFacts.Contains(key, StringComparer.Ordinal) &&
            !(key == "ic-count" && DeclaresCtrlRamCount(catalog, route, declaration)) &&
            !(key == "setting.banks" && DeclaresBankSelection(catalog, route, declaration, requestFacts[key]))))
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), ProfileCompilationIssueCodes.SelectionStale));
        }
        IcFileResult<IcRuleSelection> result = Select(catalog, route.Publication.Axes.IcId, declaration.BindingId,
            declaration.Facts.SetItems(requestFacts));
        return result is IcFileResult<IcRuleSelection>.Success success &&
            PublishedSelectionIdentityIssue(catalog, route, declaration, success.Value, requestFacts) is { } issue
            ? new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), issue.Code.ToString())) : result;
    }
}
