using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.SavedRules;

internal sealed record SavedRuleMigration(
    int FromVersion,
    Func<YamlMapping, SavedRuleResult<YamlMapping>> Migrate);

// A bump of CurrentVersion requires every adjacent step, including versions
// older than the file being read. Never replace this with a direct v1->latest.
internal sealed class SavedRuleMigrationRegistry
{
    internal const int CurrentVersion = 1;

    internal static SavedRuleMigrationRegistry Current { get; } = new(CurrentVersion, []);

    private readonly int _currentVersion;
    private readonly ImmutableArray<SavedRuleMigration> _steps;

    internal SavedRuleMigrationRegistry(int currentVersion, ImmutableArray<SavedRuleMigration> steps)
    {
        _currentVersion = currentVersion;
        _steps = steps;
    }

    internal SavedRuleResult<YamlMapping> Upgrade(YamlMapping document, SavedRuleScope scope)
    {
        SavedRuleDiagnostic? versionError = ReadVersion(document, scope, out int version);
        if (versionError is not null)
        {
            return new SavedRuleResult<YamlMapping>(null, [versionError]);
        }

        if (version > _currentVersion)
        {
            return Failure(SavedRuleDiagnosticCode.NewerSchemaVersion, document, scope);
        }

        if (_currentVersion < 1 || _steps.IsDefault ||
            _steps.Any(step => step.FromVersion < 1 || step.FromVersion >= _currentVersion) ||
            _steps.Select(static step => step.FromVersion).Distinct().Count() != _steps.Length)
        {
            return Failure(SavedRuleDiagnosticCode.InvalidMigration, document, scope);
        }

        for (int from = 1; from < _currentVersion; from++)
        {
            if (!_steps.Any(step => step.FromVersion == from))
            {
                return new SavedRuleResult<YamlMapping>(null,
                    [new SavedRuleDiagnostic(SavedRuleDiagnosticCode.MissingMigration,
                        FormattableString.Invariant($"{from}->{from + 1}"), document.Mark, scope)]);
            }
        }

        List<SavedRuleDiagnostic> diagnostics = [];
        YamlMapping current = document;
        while (version < _currentVersion)
        {
            SavedRuleMigration step = _steps.First(candidate => candidate.FromVersion == version);
            SavedRuleResult<YamlMapping> migrated = step.Migrate(current);
            diagnostics.AddRange(migrated.Diagnostics);
            if (!migrated.Succeeded || migrated.Value is not { } next)
            {
                diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidMigration, "schema-version", current.Mark, scope));
                return new SavedRuleResult<YamlMapping>(null, [.. diagnostics]);
            }

            if (ReadVersion(next, scope, out int nextVersion) is not null || nextVersion != version + 1)
            {
                return Failure(SavedRuleDiagnosticCode.InvalidMigration, next, scope);
            }

            version = nextVersion;
            current = next;
        }

        return new SavedRuleResult<YamlMapping>(current, [.. diagnostics]);
    }

    private static SavedRuleDiagnostic? ReadVersion(YamlMapping document, SavedRuleScope scope, out int version)
    {
        version = 0;
        return Optional(document, "schema-version") switch
        {
            null => new SavedRuleDiagnostic(Optional(document, "schemaVersion") is null
                ? SavedRuleDiagnosticCode.MissingSchemaVersion : SavedRuleDiagnosticCode.LegacyFormatUnsupported,
                "schema-version", document.Mark, scope),
            YamlScalar { Kind: YamlScalarKind.Integer } scalar when int.TryParse(scalar.Text,
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out version) &&
                version >= 1 => null,
            { } value => new SavedRuleDiagnostic(SavedRuleDiagnosticCode.InvalidSchemaVersion, "schema-version", value.Mark, scope),
        };
    }

    private static SavedRuleResult<YamlMapping> Failure(SavedRuleDiagnosticCode code, YamlMapping document, SavedRuleScope scope)
    {
        return new SavedRuleResult<YamlMapping>(null, [new SavedRuleDiagnostic(code, "schema-version", document.Mark, scope)]);
    }
}
