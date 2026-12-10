// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    // The admitted host carries up to three route identities. Every one that is
    // present must name the same route; the footer never picks one over another.
    private static string? FooterRouteId(IcRuleRuntimeContext runtime)
    {
        string[] routeIds = [.. new[]
        {
            runtime.Request.ResolvedCapability?.Identity.RouteId,
            runtime.Compilation.RouteId,
            runtime.Request.OutputNamingAdmission?.RouteId,
        }.OfType<string>().Distinct(StringComparer.Ordinal)];
        return routeIds is [string routeId] ? routeId : null;
    }

    private IcRuleRuntimeContext BindVendorFooter(RuleRunRequest request, IcRuleSelection selection, IcRuleRuntimeContext runtime,
        string routeId)
    {
        CompositionRunRequest original = runtime.Request;
        IcRuleCompileRequest compilation = runtime.Compilation with
        {
            FooterIntent = request.FooterIntent,
            RouteId = routeId,
        };
        CompiledComposition composition = Value(IcContractProjector.CompileVendorFooterHost(catalog, selection, compilation, original.CompiledComposition));
        return runtime with { Request = original.WithVendorFooterCompilation(composition), Compilation = compilation };
    }
}
