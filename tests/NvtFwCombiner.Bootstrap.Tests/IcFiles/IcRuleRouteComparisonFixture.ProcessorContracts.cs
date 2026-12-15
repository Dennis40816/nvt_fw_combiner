// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    // IC identity and explicit overlap remain declaration facts. An omitted
    // runtime overlap uses the host's existing ReplaceExisting policy. The host supplies
    // its resolved protocol, dynamic placement policy and diagnostic sections.
    // Output assertions are not supplied by this authoring request.
    internal static IcResolvedProcessor ResolveDeclaredProcessor(IcExternalInvocation declaration, IcStep integrity,
        ExternalProcessorProtocolPlan protocol, V2RuntimeReferenceReplacePostbuildPolicy? placement = null,
        IReadOnlyList<ExternalProcessorWriteRangeSection>? hostSections = null)
    {
        string version = declaration.Tool.Version ?? throw new InvalidDataException("IC tool version is missing.");
        OverlapPolicy overlap = integrity.Overlap ?? OverlapPolicy.ReplaceExisting;
        return new IcResolvedProcessor(declaration.InvocationId, declaration.ToolId + "-" + version, protocol, overlap, placement)
        {
            WriteSections = hostSections is null ? [] : [.. hostSections],
        };
    }

}
