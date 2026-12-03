// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap;

public sealed partial class CompositionHostServices
{
    internal IBuiltInProfileAdmissionStatus FirmwareAdmissionStatus =>
        _builtInFirmwareSource.ReadAdmissionStatus().Require();

    // The sole production selection point; a refusal must never choose V2.
    internal static IBuiltInFirmwareSource CreateBuiltInFirmwareSource()
    {
        return new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance);
    }

    internal static CanonicalCapabilityCatalogSource CreateCanonicalCapabilityCatalogSource(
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
