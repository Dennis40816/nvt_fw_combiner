// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcFacts
{
    internal ImmutableArray<IcDisclosureDeclaration> Disclosure { get; init; } = [];
    internal IcDisclosurePostbuildEnvelope? DisclosurePostbuild { get; init; }
}

internal sealed record IcDisclosureDeclaration(
    string IcId, ImmutableArray<string>? NumberProfileIds, bool? DpPerspective,
    ImmutableArray<IcDisclosureSummaryReference>? Summaries);

internal sealed record IcDisclosureSummaryReference(
    string WorkflowId, string ProfileId, string RouteId, string SelectionId, bool DeclarationOnly);

internal sealed record IcDisclosurePostbuildEnvelope(string DocumentJson, string SourceContentHash);

internal static class IcDisclosureAdmission
{
    internal static ImmutableArray<IcDisclosureDeclaration> Read(YamlNode document)
    {
        ImmutableArray<IcDisclosureDeclaration> declarations = [.. Items(document, "disclosure").Select(node =>
            new IcDisclosureDeclaration(Text(node, "ic"),
                Optional(node, "number-choice-profiles") is null ? null : Strings(node, "number-choice-profiles"),
                Optional(node, "dp-perspective") is { } perspective ? Boolean(perspective) : null,
                Optional(node, "profile-summaries") is null ? null : ReadSummaries(node)))];
        if (declarations.Select(static item => item.IcId).Distinct(StringComparer.Ordinal).Count() != declarations.Length ||
            declarations.Any(item => !Strings(document, "ic").Contains(item.IcId, StringComparer.Ordinal)))
        {
            throw Error(document, IcFileErrorCode.InvalidField, "Disclosure.IcIdentity");
        }
        return declarations;
    }

    private static ImmutableArray<IcDisclosureSummaryReference> ReadSummaries(YamlNode node)
    {
        return [.. Items(node, "profile-summaries").Select(summary =>
            new IcDisclosureSummaryReference(Text(summary, "workflow"), Text(summary, "profile-id"),
                Text(summary, "route-id"), Text(summary, "selection-id"), Text(summary, "summary-kind") switch
                {
                    "compiled" => false,
                    "declaration" => true,
                    _ => throw Error(summary, IcFileErrorCode.InvalidField, "Disclosure.ProfileSummaryDeclarations.Kind"),
                }))];
    }

    internal static IcDisclosurePostbuildEnvelope? ReadPostbuild(YamlNode document)
    {
        return Optional(document, "disclosure-postbuild") is { } node
            ? new IcDisclosurePostbuildEnvelope(Text(node, "document-json"), Text(node, "source-content-hash"))
            : null;
    }
}
