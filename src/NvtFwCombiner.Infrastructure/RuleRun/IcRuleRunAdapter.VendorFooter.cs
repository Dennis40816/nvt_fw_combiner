// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    private IcRuleRuntimeContext BindVendorFooter(RuleRunRequest request, IcRuleSelection selection, IcRuleRuntimeContext runtime)
    {
        CompositionRunRequest original = runtime.Request;
        IcRuleCompileRequest compilation = runtime.Compilation with
        {
            FooterIntent = request.FooterIntent,
            RouteId = original.ResolvedCapability?.Identity.RouteId ?? runtime.Compilation.RouteId ?? original.OutputNamingAdmission?.RouteId,
        };
        CompiledComposition composition = Value(IcContractProjector.CompileVendorFooterHost(catalog, selection, compilation, original.CompiledComposition));
        return runtime with { Request = original.WithVendorFooterCompilation(composition), Compilation = compilation };
    }
}
