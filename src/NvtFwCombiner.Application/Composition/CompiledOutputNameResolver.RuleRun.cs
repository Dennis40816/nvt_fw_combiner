// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class CompiledOutputNameResolver
{
    internal static OutputNameResolution ResolveRule(
        CompositionRunRequest request, IReadOnlyDictionary<string, byte[]> inputs,
        IReadOnlyList<InputArtifactSummary> summaries, DateTimeOffset startedAtUtc, DateTimeOffset localRunDate)
    {
        CompiledOutputNamingRequirement naming = request.CompiledComposition.V2Details.OutputNamingRequirement;
        return request.CompiledComposition.V2Details.ExperienceId == ExperienceIds.StandardMerge &&
            naming.RendererKind == CompiledOutputNameRendererKind.NormalFlashCodeV1
            ? ResolveNormal(request.CompiledComposition.V2Details.Provenance.Context.MemberId,
                naming, request.OutputFileName, request.IsOutputFileNameOverride,
                request.OutputNamingInspection, summaries, startedAtUtc, request.OutputNamingAdmission,
                markUnverified: UnverifiedCandidateOutputName.Applies(request.CompiledComposition), runDateLocal: localRunDate)
            : Resolve(request, inputs, summaries, startedAtUtc, runDateLocal: localRunDate);
    }

    internal static OutputNameResolution ResolveRuleTemplate(string template, IReadOnlyList<OutputNameTokenValue> values,
        string? requestedName, DateTimeOffset startedAtUtc, string dateSource)
    {
        string automatic = ResolveTemplate(template, values);
        if (requestedName is not null)
        {
            CompiledOutputNamingRequirement.ValidateRuntimeLiteralFileName(requestedName, nameof(requestedName));
        }
        string fileName = requestedName ?? automatic;
        return new OutputNameResolution(fileName, new OutputNamingSummary("rule-template-v1", template, automatic, fileName,
            requestedName is not null, dateSource, startedAtUtc, [.. values.Select(static value => value.Summary)]), []);
    }

}
