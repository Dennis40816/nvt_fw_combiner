// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        return Missing<BuiltInFirmwareCatalogBindings>("Catalog.RoutePublicationAndCompiledDefinitions");
    }

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        return Missing<ICanonicalDynamicCompilationAdapter>("Compilation.ProvenanceAndRuntimeAdmission");
    }
}
