// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private static readonly BuiltInProfileAdmission _embeddedAdmission = new(BuiltInProfileAdmissionSource.EmbeddedIc);

    // IsValueCreated stays false during admission. Observation never starts or waits for the load.
    public BuiltInProfileAdmission? Current => _catalog.IsValueCreated &&
        _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Available ? _embeddedAdmission : null;

    // Assembly only: Application runs the existing synchronous admission before materializing routes.
    public BuiltInFirmwareCatalogBindings CreateDeferredCatalogBindings()
    {
        return AssembleCatalogBindings();
    }
}
