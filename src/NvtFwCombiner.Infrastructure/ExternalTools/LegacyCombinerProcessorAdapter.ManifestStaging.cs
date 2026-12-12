// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Contracts.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

internal sealed partial class LegacyCombinerProcessorAdapter
{
    private static async ValueTask<Dictionary<string, string>> MaterializeStagedArtifactsAsync(
        ExternalProcessorRequest request,
        string runDirectory,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> artifactPaths = new(StringComparer.Ordinal);
        foreach (ExternalProcessorStagedArtifact artifact in request.StagedArtifacts)
        {
            string path = Path.Combine(runDirectory, $"artifact-{artifact.ArtifactId}.bin");
            _ = artifactPaths.TryAdd(artifact.ArtifactId, path);
            await File.WriteAllBytesAsync(path, artifact.Bytes, cancellationToken).ConfigureAwait(false);
        }

        return artifactPaths;
    }

    private static bool TryExpandArguments(
        IEnumerable<string> arguments,
        string workBin,
        string outputBin,
        string runDirectory,
        IReadOnlyDictionary<string, string> stagedArtifactPaths,
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        out IReadOnlyList<string>? expandedArguments,
        out CompositionIssue? issue)
    {
        HashSet<string> usedArtifactIds = new(StringComparer.Ordinal);
        List<string> expanded = [];
        foreach (string template in arguments)
        {
            string argument = template
                .Replace(ExternalCombinerStagingTokens.WorkBin, workBin, StringComparison.Ordinal)
                .Replace(ExternalCombinerStagingTokens.OutputBin, outputBin, StringComparison.Ordinal)
                .Replace(ExternalCombinerStagingTokens.RunDirectory, runDirectory, StringComparison.Ordinal);
            foreach ((string artifactId, string artifactPath) in stagedArtifactPaths)
            {
                string token = ExternalCombinerStagingTokens.Artifact(artifactId);
                if (argument.Contains(token, StringComparison.Ordinal))
                {
                    _ = usedArtifactIds.Add(artifactId);
                    argument = argument.Replace(token, artifactPath, StringComparison.Ordinal);
                }
            }

            if (argument.Contains("{staging.artifact.", StringComparison.Ordinal))
            {
                expandedArguments = null;
                issue = new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactUnknown,
                    "External processor manifest references an artifact that the plan did not stage.");
                return false;
            }

            expanded.Add(argument);
        }

        ExternalProcessorStagedArtifact? unusedArtifact = stagedArtifacts.FirstOrDefault(
            artifact => !usedArtifactIds.Contains(artifact.ArtifactId));
        if (unusedArtifact is not null)
        {
            expandedArguments = null;
            issue = new CompositionIssue(
                ExternalToolIssueCodes.StagedArtifactUnused,
                $"External processor staged artifact '{unusedArtifact.ArtifactId}' is not referenced by the manifest.");
            return false;
        }

        expandedArguments = expanded;
        issue = null;
        return true;
    }

    private static CompositionIssue? FindUnexpectedStagingFileIssue(
        string runDirectory,
        string inputMode,
        ExternalCombinerToolManifest manifest,
        IEnumerable<string> stagedArtifactPaths)
    {
        HashSet<string> allowed = new(StringComparer.OrdinalIgnoreCase)
        {
            WorkFileName,
        };
        if (string.Equals(inputMode, "input-output-file", StringComparison.Ordinal))
        {
            _ = allowed.Add(OutputFileName);
        }

        foreach (string path in stagedArtifactPaths)
        {
            _ = allowed.Add(Path.GetFileName(path));
        }

        foreach (string name in manifest.AllowedExtraOutputFiles)
        {
            _ = allowed.Add(name);
        }

        foreach (string entry in Directory.EnumerateFileSystemEntries(runDirectory))
        {
            string name = Path.GetFileName(entry);
            if (!allowed.Contains(name) || Directory.Exists(entry))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.UnexpectedOutputFile,
                    $"External processor produced unexpected staging entry '{name}'.");
            }
        }

        return null;
    }

    private static async ValueTask<CompositionIssue?> VerifyStagedArtifactsUnchangedAsync(
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        Dictionary<string, string> stagedArtifactPaths,
        CancellationToken cancellationToken)
    {
        foreach (ExternalProcessorStagedArtifact artifact in stagedArtifacts)
        {
            string path = stagedArtifactPaths[artifact.ArtifactId];
            if (!File.Exists(path))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactModified,
                    $"External processor removed staging artifact '{artifact.ArtifactId}'.");
            }

            if (!await StagedArtifactFileVerifier
                    .MatchesAsync(path, artifact.Bytes, cancellationToken)
                    .ConfigureAwait(false))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactModified,
                    $"External processor modified staging artifact '{artifact.ArtifactId}'.");
            }
        }

        return null;
    }

}
