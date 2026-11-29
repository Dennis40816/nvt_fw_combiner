// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class AcceptedSessionCompositionExecution
{
    internal static IArtifactReader CreateRuleSnapshotReader(IReadOnlyDictionary<string, byte[]> artifacts)
    {
        return new AcceptedSessionExecutionInputs.AcceptedArtifactReader(artifacts);
    }

    // Compatibility only: old mode callers retain their existing exception
    // contract. RuleRun consumes the typed check result from the same owner.
    // Delete this wrapper after the last old mode caller moves to RuleRun.
    internal static async ValueTask VerifySelectedFilesAsync(IReadOnlyList<InputArtifactBinding> bindings,
        ISelectedFileContentInspector inspector, CancellationToken cancellationToken)
    {
        ImmutableArray<CompositionIssue> issues = await CheckSelectedFilesAsync(bindings, inspector, cancellationToken).ConfigureAwait(false);
        if (!issues.IsEmpty)
        {
            throw new CompositionPreRunRefusalException(issues);
        }
    }
}
