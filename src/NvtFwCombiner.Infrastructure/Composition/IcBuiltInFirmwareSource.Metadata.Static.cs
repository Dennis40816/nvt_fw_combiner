// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    /// <summary>Projects route metadata from the admitted exact plan binding.</summary>
    internal BuiltInFirmwareSourceResult<MetadataPlanDefinition> CreateStaticMetadata(
        CapabilityRouteIdentity identity, IcRuleSelection selection, IcPublishedProfile profile,
        IcPhysicalMapCompilationContext context, CompiledInputContract inputs, IcPublishedPlanBinding planBinding)
    {
        return Publication.CreateStaticMetadata(identity, selection, profile, context, inputs, planBinding);
    }
}
