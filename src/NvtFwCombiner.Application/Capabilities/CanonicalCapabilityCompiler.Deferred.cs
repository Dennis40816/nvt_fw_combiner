// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.Capabilities;

internal sealed partial class CanonicalCapabilityCompilerAdapter
{
    // The factory retains its refusal contract when an early compiler caller forces admission.
    internal CanonicalCapabilityCompilerAdapter(
        ICanonicalCapabilityQuery catalog,
        Func<ICanonicalDynamicCompilationAdapter> createDynamicCompiler)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _dynamicCompiler = new(createDynamicCompiler, LazyThreadSafetyMode.ExecutionAndPublication);
    }
}
