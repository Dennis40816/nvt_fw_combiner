using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>Projects the canonical v1 reader/writer results through the inward file port.</summary>
public sealed class SavedRuleFileCodec : ISavedRuleFileCodec
{
    /// <inheritdoc />
    public SavedRuleFileValidation Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (IsLegacyJson(text))
        {
            return new SavedRuleFileValidation(SavedRuleFileStatus.RebuildRequired, null,
                SavedRuleFileMigrationNotice.RebuildRequired,
                [new SavedRuleFileDiagnostic("LegacyFormatUnsupported", "$", 1, 1, "Rebuild this legacy saved composition rule.")]);
        }

        SavedRuleResult<SavedRuleDocument> read = SavedRuleReader.Read(text, SavedRuleScope.UserRule);
        if (!read.Succeeded || read.Value is not { } document)
        {
            SavedRuleFileStatus status = read.Diagnostics.Any(static diagnostic => diagnostic.Code == SavedRuleDiagnosticCode.LegacyFormatUnsupported)
                ? SavedRuleFileStatus.RebuildRequired
                : read.Diagnostics.Any(static diagnostic => diagnostic.Code == SavedRuleDiagnosticCode.NewerSchemaVersion)
                    ? SavedRuleFileStatus.NewerSchemaVersion : SavedRuleFileStatus.InvalidDocument;
            return new SavedRuleFileValidation(status, null,
                status == SavedRuleFileStatus.RebuildRequired ? SavedRuleFileMigrationNotice.RebuildRequired : SavedRuleFileMigrationNotice.None,
                Project(read.Diagnostics));
        }

        SavedRuleResult<string> written = SavedRuleWriter.Write(document, SavedRuleScope.UserRule);
        return new SavedRuleFileValidation(written.Succeeded ? SavedRuleFileStatus.Success : SavedRuleFileStatus.InvalidDocument,
            written.Value is { } canonical ? new SavedRuleFileDocument(document.RuleId, canonical) : null,
            SavedRuleFileMigrationNotice.None, Project(read.Diagnostics.Concat(written.Diagnostics)));
    }

    private static SavedRuleFileDiagnostic[] Project(IEnumerable<SavedRuleDiagnostic> diagnostics)
    {
        return [.. diagnostics.Select(static diagnostic => new SavedRuleFileDiagnostic(
            diagnostic.Code.ToString(), diagnostic.Subject, diagnostic.Mark.Line, diagnostic.Mark.Column, diagnostic.Detail))];
    }

    private static bool IsLegacyJson(string text)
    {
        if (!text.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("schemaVersion", out _);
        }
        catch (JsonException)
        {
            // Malformed JSON is returned to the canonical reader for located refusal.
            return false;
        }
    }
}
