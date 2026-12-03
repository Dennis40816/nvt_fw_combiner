using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

internal sealed record BoundSavedRule(
    SavedRuleDocument Document,
    string IcId,
    string? BaseRuleId,
    IcFacts Ic,
    IcLayout Layout);

// Resolves against an already admitted IcFileTreeLoader snapshot. Success means
// references bind; it grants no support, execution or publication authority.
internal static partial class SavedRuleBinder
{
    internal static SavedRuleResult<BoundSavedRule> Bind(
        SavedRuleDocument document, IcRuleCatalog catalog, SavedRuleIdHistory history,
        IReadOnlyDictionary<string, string> observedContentHashes, SavedRuleScope scope)
    {
        SavedRuleResult<string> admission = SavedRuleWriter.Write(document, scope);
        if (!admission.Succeeded)
        {
            return new SavedRuleResult<BoundSavedRule>(null, admission.Diagnostics);
        }

        if (history.CheckCatalog(catalog, scope) is { } historyError)
        {
            return new SavedRuleResult<BoundSavedRule>(null, [historyError]);
        }

        SavedRuleResult<string> icResolution = history.Resolve(SavedRuleIdKind.Ic, document.IcId, scope);
        if (!icResolution.Succeeded || icResolution.Value is not { } icId)
        {
            return new SavedRuleResult<BoundSavedRule>(null, icResolution.Diagnostics);
        }

        IcFacts[] candidates = [.. catalog.Ics.Values.Where(ic => ic.IcIds.Contains(icId, StringComparer.Ordinal))];
        if (candidates.Length != 1)
        {
            return Failure(SavedRuleDiagnosticCode.MissingIc, icId, scope);
        }

        IcFacts ic = candidates[0];
        if (!ic.Layouts.TryGetValue(document.LayoutId, out IcLayout? layout))
        {
            return Failure(SavedRuleDiagnosticCode.MissingLayout, document.LayoutId, scope);
        }

        SavedRuleResult<string>? baseResolution = document.BaseRuleId is { } parent
            ? history.Resolve(SavedRuleIdKind.Rule, parent, scope) : null;
        if (baseResolution is { Succeeded: false })
        {
            return new SavedRuleResult<BoundSavedRule>(null, baseResolution.Diagnostics);
        }

        string? baseId = baseResolution?.Value;
        ImmutableArray<IcRulePlan> plans = Plans(catalog, ic, icId, layout.Id, baseId);
        if (baseId is not null && plans.IsEmpty)
        {
            return Failure(SavedRuleDiagnosticCode.MissingRule, baseId, scope);
        }

        List<SavedRuleDiagnostic> diagnostics = [];
        Settings(document, plans, scope, diagnostics);
        Inputs(document, layout, scope, diagnostics);
        (IcLayout Layout, ImmutableHashSet<string> Preserved) effective = SharedRuleIntegrity(catalog, ic, icId, baseId, layout, scope, diagnostics);
        Steps(document, catalog, effective.Layout, effective.Preserved, scope, diagnostics);
        LayoutDiagnostics(effective.Layout, scope, diagnostics);
        HashNotice(document, icId, observedContentHashes, scope, diagnostics);
        BoundSavedRule? result = diagnostics.Any(static diagnostic => diagnostic.Severity == SavedRuleDiagnosticSeverity.Error)
            ? null : new BoundSavedRule(document, icId, baseId, ic, effective.Layout);
        return new SavedRuleResult<BoundSavedRule>(result, [.. diagnostics]);
    }

    private static ImmutableArray<IcRulePlan> Plans(
        IcRuleCatalog catalog, IcFacts ic, string icId, string layoutId, string? baseId)
    {
        return [.. ic.Bindings.Values
            .Where(binding => binding.IcRefs.Contains(icId, StringComparer.Ordinal) && (baseId is null || binding.RuleId == baseId))
            .Where(binding => catalog.Rules.TryGetValue(binding.RuleId, out IcRule? rule) && rule.IcRefs.Contains(icId, StringComparer.Ordinal))
            .SelectMany(binding => binding.Plans.Where(link => link.LayoutId == layoutId)
                .Select(link => (Rule: binding.RuleId, link.PlanId)))
            .Distinct().Select(link => catalog.Rules[link.Rule].Plans[link.PlanId])];
    }

    private static void Settings(
        SavedRuleDocument document, ImmutableArray<IcRulePlan> plans, SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        foreach (SavedRuleValue setting in document.Settings)
        {
            IcSetting[] declarations = [.. plans.SelectMany(static plan => plan.Settings)
                .Where(declaration => declaration.Id == setting.Id)];
            if (declarations.Length != 1)
            {
                diagnostics.Add(new SavedRuleDiagnostic(declarations.Length == 0
                    ? SavedRuleDiagnosticCode.MissingSetting : SavedRuleDiagnosticCode.AmbiguousSetting,
                    setting.Id, new SourceMark(1, 1), scope));
                continue;
            }

            try
            {
                ImmutableDictionary<string, IcFactValue>.Builder active = ImmutableDictionary.CreateBuilder<string, IcFactValue>(StringComparer.Ordinal);
                active.Add("setting." + setting.Id, setting.Value);
                IcRuleSelector.ApplySetting(active, declarations[0], "setting.", new SourceMark(1, 1));
            }
            catch (IcBindingException error)
            {
                diagnostics.Add(SavedRuleDiagnostic.FromIc(error.Error, scope));
            }
        }
    }

    private static void Inputs(
        SavedRuleDocument document, IcLayout layout, SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        foreach (SavedRuleInput input in document.Inputs.Where(input => !layout.Inputs.ContainsKey(input.Id)))
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.MissingInput, input.Id, layout.Mark, scope));
        }
    }

    private static void Steps(
        SavedRuleDocument document, IcRuleCatalog catalog, IcLayout layout, ImmutableHashSet<string> preserved,
        SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        foreach (SavedRuleStep.BuiltIn step in document.Pre.Concat(document.Steps).Concat(document.Post).OfType<SavedRuleStep.BuiltIn>())
        {
            IcStep declaration = step.Declaration;
            if (declaration.From is { } from)
            {
                Endpoint(layout, from, scope, diagnostics);
            }

            if (declaration.To is { } to)
            {
                Endpoint(layout, to, scope, diagnostics);
            }

            if (declaration.Run is { } run)
            {
                ImmutableArray<IcIntegrity> declared = [.. layout.Integrity.Where(integrity => integrity.Run == run)];
                if (declared.IsEmpty || !catalog.Invocations.ContainsKey(run))
                {
                    diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.MissingInvocation, run, declaration.Mark, scope));
                }
                else if (declared.Any(static integrity => integrity.Kind is "unknown" or "none"))
                {
                    diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.UnknownIntegrity, run, declaration.Mark, scope));
                }
            }
        }

        // Only a matching shared rule can supply preservation authority.
        foreach (IcIntegrity integrity in layout.Integrity.Where(integrity => integrity.Kind == "unknown" ||
            (integrity.Kind == "preserve" && !preserved.Contains(integrity.Id))))
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.UnknownIntegrity, integrity.Id, layout.Mark, scope, integrity.Reason));
        }
    }

    private static void Endpoint(IcLayout layout, IcEndpoint endpoint, SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        if (endpoint is not IcEndpoint.Region reference || !layout.Regions.TryGetValue(reference.RegionId, out IcRegion? region))
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.MissingRegion,
                endpoint is IcEndpoint.Region missing ? missing.RegionId : "region", endpoint.Mark, scope));
            return;
        }

        if (endpoint.Space != region.Space)
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidAddressSpace, reference.RegionId, endpoint.Mark, scope, endpoint.Space));
            return;
        }

        try
        {
            _ = IcRuleRanges.Resolve(layout, endpoint);
        }
        catch (IcBindingException error)
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidRange, reference.RegionId, endpoint.Mark, scope, Cause: error.Error));
        }
    }

    private static void LayoutDiagnostics(IcLayout layout, SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        foreach (IcFileError issue in layout.RegionIssues)
        {
            diagnostics.Add(new SavedRuleDiagnostic(issue.Code is IcFileErrorCode.RegionPartitionDiscontinuity or IcFileErrorCode.RegionPartitionIncomplete
                ? SavedRuleDiagnosticCode.LayoutDiagnostic : SavedRuleDiagnosticCode.InvalidRange,
                issue.Subject ?? layout.Id, issue.Mark, scope, Cause: issue));
        }
    }

    private static void HashNotice(
        SavedRuleDocument document, string icId, IReadOnlyDictionary<string, string> hashes,
        SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        if (document.IcContentHash is not { } saved)
        {
            return;
        }

        if (!hashes.TryGetValue(icId, out string? current))
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.ContentHashUnavailable, icId, new SourceMark(1, 1), scope));
        }
        else if (!StringComparer.Ordinal.Equals(saved, current))
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.ContentHashChanged, icId, new SourceMark(1, 1), scope,
                $"{saved} -> {current}"));
        }
    }

    private static SavedRuleResult<BoundSavedRule> Failure(SavedRuleDiagnosticCode code, string id, SavedRuleScope scope)
    {
        return new SavedRuleResult<BoundSavedRule>(null, [new SavedRuleDiagnostic(code, id, new SourceMark(1, 1), scope)]);
    }
}
