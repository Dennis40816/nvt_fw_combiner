using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    internal static bool TryCreateGeneralMergeDraft(
        IGeneralAuthoring authoring,
        ParsedCliOptions options,
        TextWriter error,
        [NotNullWhen(true)] out GeneralMergeDraftState? draft)
    {
        draft = null;
        List<string> values = options.GetValues("--mapping");
        if (values.Count == 0)
        {
            error.WriteLine("error: at least one --mapping <source-start+target-start+length=path> value is required for Customized Merge");
            return false;
        }

        if (!options.RequireOption("--size", error, out string? outputLength, allowBlank: false))
        {
            return false;
        }

        List<AuthoringMappingState> items = [];
        string? syntaxError = null;
        foreach (string value in values)
        {
            if (!CliOptionParser.TrySplitAssignment(value, out string rangeText, out string path))
            {
                syntaxError = "expected <source-start+target-start+length=path>, for example --mapping 0x0+0x100+0x20=C:\\path\\source.bin";
                break;
            }
            if (path.Length == 0)
            {
                syntaxError = "path must not be empty";
                break;
            }

            string[] parts = rangeText.Split('+', StringSplitOptions.TrimEntries);
            if (parts.Length != 3)
            {
                syntaxError = "expected non-negative source start, non-negative target start, and positive length";
                break;
            }

            items.Add(GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                GeneralMergeIds.MappingId(items.Count + 1), Path.GetFullPath(path), parts[0], parts[1], parts[2]));
        }

        GeneralMergeDraftPreparation prepared = authoring.PrepareMergeDraft(
            outputLength, options.Values.GetValueOrDefault("--fill"), items);
        foreach (CompositionIssue issue in prepared.Issues)
        {
            error.WriteLine($"error: {issue.Code}: {issue.Message}");
        }
        if (syntaxError is not null)
        {
            error.WriteLine($"error: --mapping row {items.Count + 1}: {syntaxError}");
            return false;
        }

        draft = prepared.Draft;
        return draft is not null;
    }
}
