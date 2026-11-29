using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

internal enum SavedRuleIdKind { Ic, Rule }

internal sealed record SavedRuleAlias(SavedRuleIdKind Kind, string PreviousId, string CurrentId);

internal sealed record SavedRuleDeprecation(SavedRuleIdKind Kind, string Id, string Reason);

// History is a host-supplied immutable declaration, not guessed from filenames
// or hashes. A source schema's untyped local aliases are not global IC aliases.
internal sealed class SavedRuleIdHistory
{
    private readonly ImmutableDictionary<(SavedRuleIdKind Kind, string Id), SavedRuleAlias> _aliases;
    private readonly ImmutableDictionary<(SavedRuleIdKind Kind, string Id), SavedRuleDeprecation> _deprecations;

    private SavedRuleIdHistory(
        ImmutableDictionary<(SavedRuleIdKind Kind, string Id), SavedRuleAlias> aliases,
        ImmutableDictionary<(SavedRuleIdKind Kind, string Id), SavedRuleDeprecation> deprecations)
    {
        _aliases = aliases;
        _deprecations = deprecations;
    }

    internal static SavedRuleResult<SavedRuleIdHistory> Create(
        IEnumerable<SavedRuleAlias> aliases, IEnumerable<SavedRuleDeprecation> deprecations, SavedRuleScope scope)
    {
        SavedRuleAlias[] aliasSnapshot = [.. aliases];
        SavedRuleDeprecation[] deprecationSnapshot = [.. deprecations];
        if (aliasSnapshot.Any(static alias => !Enum.IsDefined(alias.Kind) ||
                string.IsNullOrWhiteSpace(alias.PreviousId) || string.IsNullOrWhiteSpace(alias.CurrentId)) ||
            deprecationSnapshot.Any(static record => !Enum.IsDefined(record.Kind) ||
                string.IsNullOrWhiteSpace(record.Id) || string.IsNullOrWhiteSpace(record.Reason)))
        {
            return new SavedRuleResult<SavedRuleIdHistory>(null,
                [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidHistory, "history", new SourceMark(1, 1), scope)]);
        }

        IcFileResult<IcFileIdIndex> index = IcFileIdIndex.Create(
            aliasSnapshot.Select(static alias => new IdDeclaration(alias.Kind.ToString(), alias.PreviousId, new SourceMark(1, 1)))
                .Concat(deprecationSnapshot.Select(static record => new IdDeclaration(record.Kind.ToString(), record.Id, new SourceMark(1, 1)))));
        if (index is IcFileResult<IcFileIdIndex>.Failure failure)
        {
            return new SavedRuleResult<SavedRuleIdHistory>(null, [SavedRuleDiagnostic.FromIc(failure.Error, scope)]);
        }

        SavedRuleIdHistory history = new(
            aliasSnapshot.ToImmutableDictionary(static alias => (alias.Kind, alias.PreviousId)),
            deprecationSnapshot.ToImmutableDictionary(static record => (record.Kind, record.Id)));
        foreach (SavedRuleAlias alias in aliasSnapshot)
        {
            SavedRuleResult<string> resolution = history.Resolve(alias.Kind, alias.PreviousId, scope);
            if (resolution.Diagnostics.Any(static diagnostic => diagnostic.Code == SavedRuleDiagnosticCode.AliasCycle))
            {
                return new SavedRuleResult<SavedRuleIdHistory>(null, resolution.Diagnostics);
            }
        }

        return new SavedRuleResult<SavedRuleIdHistory>(history, []);
    }

    internal SavedRuleResult<string> Resolve(SavedRuleIdKind kind, string id, SavedRuleScope scope)
    {
        if (!Enum.IsDefined(kind))
        {
            return new SavedRuleResult<string>(null,
                [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidHistory, id, new SourceMark(1, 1), scope)]);
        }

        HashSet<string> visited = new(StringComparer.Ordinal);
        string current = id;
        while (visited.Add(current))
        {
            if (_deprecations.TryGetValue((kind, current), out SavedRuleDeprecation? deprecated))
            {
                return new SavedRuleResult<string>(null,
                    [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.DeprecatedId, current, new SourceMark(1, 1), scope, deprecated.Reason)]);
            }

            if (!_aliases.TryGetValue((kind, current), out SavedRuleAlias? alias))
            {
                return new SavedRuleResult<string>(current, []);
            }

            current = alias.CurrentId;
        }

        return new SavedRuleResult<string>(null,
            [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.AliasCycle, id, new SourceMark(1, 1), scope)]);
    }

    internal SavedRuleDiagnostic? CheckCatalog(IcRuleCatalog catalog, SavedRuleScope scope)
    {
        IEnumerable<IdDeclaration> current = catalog.Ics.Values.SelectMany(static ic => ic.IcIds)
            .Select(static id => new IdDeclaration(SavedRuleIdKind.Ic.ToString(), id, new SourceMark(1, 1)))
            .Concat(catalog.Rules.Keys.Select(static id => new IdDeclaration(SavedRuleIdKind.Rule.ToString(), id, new SourceMark(1, 1))));
        IEnumerable<IdDeclaration> historical = _aliases.Keys.Concat(_deprecations.Keys)
            .Select(static key => new IdDeclaration(key.Kind.ToString(), key.Id, new SourceMark(1, 1)));
        IcFileResult<IcFileIdIndex> result = IcFileIdIndex.Create(current.Concat(historical));
        return result is IcFileResult<IcFileIdIndex>.Failure failure ? SavedRuleDiagnostic.FromIc(failure.Error, scope) : null;
    }
}
