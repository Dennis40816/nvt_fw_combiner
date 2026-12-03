// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial class IcPublishedPlanBinding
{
    internal bool IsBoundIntegrityDiagnostic(IcFileError error, IcRuleSelection selection)
    {
        return error.Code == IcFileErrorCode.MissingFact &&
            Selection.SourcePath == selection.Ic.SourcePath && Selection.BindingId == selection.Binding.Id &&
            Selection.LayoutId == selection.Layout.Id && Selection.PlanId == selection.Plan.Id &&
            selection.Layout.Integrity.Any(integrity => integrity.Kind == "unknown" && error.Subject == "integrity." + integrity.Id) &&
            (Kind == IcPublishedPlanBindingKind.Exact || RuntimeIntegrityError(selection) is null);
    }

    private IcFileError? RuntimeIntegrityError(IcRuleSelection selection)
    {
        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(_catalog!, Route.Publication.Axes.IcId,
            Selection.BindingId, Selection.Facts);
        if (result is IcFileResult<IcRuleSelection>.Failure failure)
        {
            return failure.Error;
        }
        IcRuleSelection published = ((IcFileResult<IcRuleSelection>.Success)result).Value;
        IcLayout layout;
        try
        {
            IcPlanBinding link = published.Binding.Plans.First(item => item.LayoutId == published.Layout.Id);
            layout = IcRuleBinder.IntegrityLayout(selection.Layout, link with
            {
                Integrity = [.. published.Layout.Integrity.Where(item => item.Kind == "preserve" &&
                    selection.Layout.Integrity.Any(current => current.Id == item.Id && current.Kind == "unknown"))],
            });
        }
        catch (IcBindingException error)
        {
            return IcMetadataProjector.UnknownIntegrityErrors(selection.Layout).First(item => item.Subject == error.Error.Subject);
        }
        HashSet<string> inherited = published.Layout.Integrity.Where(item => item.Kind == "unknown" &&
            layout.Integrity.Any(current => current.Id == item.Id && current.Kind == "unknown" &&
                current.WriteLocations.SequenceEqual(item.WriteLocations) && current.ReadLocations.SequenceEqual(item.ReadLocations)))
            .Select(static item => "integrity." + item.Id).ToHashSet(StringComparer.Ordinal);
        return IcMetadataProjector.UnknownIntegrityErrors(layout).FirstOrDefault(error => !inherited.Contains(error.Subject!));
    }
}
