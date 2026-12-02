// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Bootstrap;

public sealed partial class CompositionHostServices
{
    // The sole production selection point. Switch only after every IC-backed
    // product and route gate is complete; a refusal must never choose V2.
    internal static IBuiltInFirmwareSource CreateBuiltInFirmwareSource()
    {
        return new V2BuiltInFirmwareSource();
    }

    private static CanonicalCapabilityCatalogSource CreateCanonicalCapabilityCatalogSource(
        IBuiltInFirmwareSource firmwareSource, Func<CanonicalCapabilityPolicySnapshot>? loadPolicy)
    {
        BuiltInFirmwareCatalogBindings bindings = firmwareSource.CreateCatalogBindings().Require();
        return new CanonicalCapabilityCatalogSource(
            loadPolicy ?? bindings.LoadPolicy,
            bindings.IsDynamicRoute,
            bindings.ResolveCompiledRoute,
            bindings.CreateDynamicRouteResolver,
            bindings.LoadDisclosure,
            bindings.LoadFullImageMetadataPlans,
            bindings.PreloadDependencies);
    }

    private static CompositionHostServices CreateWithPolicy(
        Func<CanonicalCapabilityPolicySnapshot>? loadPolicy, string localStateDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localStateDirectory);
        LocalFileStore files = new();
        ToolchainRuntimeConfigurationSession session = new(
            new ToolchainRuntimeConfigurationStorage(files, Path.Combine(localStateDirectory, ToolchainRuntimeFileName)),
            new ToolchainRuntimeCandidateInspector(files, RuntimeTrustProbeProcess.CreateDefault()));
        return Create(new ExternalProcessorEnvironmentLoader(session), loadPolicy, localStateDirectory,
            localFiles: files, toolchainConfiguration: session);
    }
}
