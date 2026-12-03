// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>> ResolveCtrlRamProcessors(
        IcRuleSelection selection, V2RuntimeReferenceReplaceCompileRequest request)
    {
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark)))
        {
            if (step.Run is null || !_source.Catalog.Require().Invocations.TryGetValue(step.Run, out IcInvocation? invocation) ||
                invocation is not IcExternalInvocation external || external.Tool.Version is null || request.ProcessorProtocolPlan is null)
            {
                return _source.Missing<ImmutableDictionary<string, IcResolvedProcessor>>("Dynamic.ReferenceReplace.ProcessorProtocol");
            }
            processors.Add(step.Run, new IcResolvedProcessor(external.InvocationId, external.ToolId + "-" + external.Tool.Version,
                request.ProcessorProtocolPlan, step.Overlap ?? OverlapPolicy.ReplaceExisting, request.PostbuildPolicy)
            {
                WriteSections = [.. request.PostbuildWriteRangeSections],
            });
        }
        return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>>.Available(processors.ToImmutable());
    }

    private static IcResolvedProcessor ResolveManifestProcessor(IcRuleCatalog catalog, string run, IcRuleSelection selection)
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
        return new IcResolvedProcessor(host.ProcessorId, host.ToolBindingId, null, OverlapPolicy.ReplaceExisting)
        {
            ManifestInvocation = new IcResolvedManifestInvocation(host.ProcessorId, host.ToolBindingId,
                declaration.ToolId, declaration.Tool, host.InputMode, host.ArgumentTemplate),
        };
    }
}
