// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal static ImmutableDictionary<string, IcResolvedProcessor> ResolveMapBoundProcessors(
        IcRuleCatalog catalog, IcRuleSelection selection)
    {
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        IEnumerable<string> runs = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
            .Select(step => step.Run ?? throw IcBuiltInFirmwareSource.StaticMissing(selection, "MapBound.ProcessorInvocation"))
            .Distinct(StringComparer.Ordinal);
        foreach (string run in runs)
        {
            if (!catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation declaration)
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, selection.Plan.Mark, run));
            }
            ExternalCombinerInvocationProfile[] matches = [.. ExternalCombinerInvocationCatalog.All.Where(
                candidate => candidate.ProcessorId == declaration.InvocationId)];
            if (matches is not [ExternalCombinerInvocationProfile host])
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    declaration.Stage.Mark, "manifest.invocation", declaration.InvocationId));
            }

            // The IC compiler admits the declared tool identity and geometry
            // against this closed host command; package validation stays with the runtime tool registry.
            processors.Add(run, new IcResolvedProcessor(host.ProcessorId, host.ToolBindingId, null, OverlapPolicy.ReplaceExisting)
            {
                ManifestInvocation = new IcResolvedManifestInvocation(host.ProcessorId, host.ToolBindingId,
                    declaration.ToolId, declaration.Tool, host.InputMode, host.ArgumentTemplate),
            });
        }
        return processors.ToImmutable();
    }
}
