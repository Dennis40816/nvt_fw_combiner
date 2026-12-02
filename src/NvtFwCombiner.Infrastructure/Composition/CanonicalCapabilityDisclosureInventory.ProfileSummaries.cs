// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class CanonicalCapabilityDisclosureInventory
{
    internal static CapabilityProfileSummary CreateProfileSummary(
        CompiledComposition composition, string profileId, string icId, CompositionKind compositionKind)
    {
        ArgumentNullException.ThrowIfNull(composition);
        return new CapabilityProfileSummary(profileId, icId, compositionKind,
            Array.AsReadOnly<string>([.. composition.Plan.RequiredInputAddressSpaceIds]),
            composition.V2Details.OutputNamingRequirement.FileNameTemplate,
            composition.V2Details.IcNumberInputMode, CompileSucceeded: true, [], DeclarationReady: true);
    }
}
