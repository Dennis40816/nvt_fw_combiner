// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class CompiledOutputNameResolver
{
    // Feature: NfcLdcVersionNaming
    private static string AddLdcVersionToken(string template, string tpTokenId,
        List<OutputNameTokenValue> tokens, AcceptedOutputNamingInspection? inspection,
        IReadOnlyList<InputArtifactSummary> summaries)
    {
        if (inspection is null || inspection.Plan.Definition.SourceIdentity is { IncludeLdcVersionInName: false } ||
            !inspection.TryGetOutputNamingSource("ldc-version-display",
                CompositionAddressSpaceIds.LdcInput, summaries, out string? space, out string? hash))
        {
            return template;
        }

        byte? version = LdcVersionMetadataProjector.Read(inspection.Snapshot);
        tokens.Add(new OutputNameTokenValue("ldc-version",
            version is { } value ? FormattableString.Invariant($"{value:X2}") : null,
            space, hash, "canonical-ldc-version", MissingValue: "xx"));
        return template.Replace("{" + tpTokenId + "}", "{" + tpTokenId + "}L{ldc-version}", StringComparison.Ordinal);
    }
}
