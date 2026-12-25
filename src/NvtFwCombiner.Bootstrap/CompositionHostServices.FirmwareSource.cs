// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Bootstrap;

public sealed partial class CompositionHostServices
{
    /// <summary>Reads the production vendor declarations for the selected route.</summary>
    public (IReadOnlyList<VendorChoice> Vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> Capabilities) ReadVendorOptions(string routeId)
    {
        return _builtInFirmwareSource.ReadVendorOptions(routeId);
    }

    internal IBuiltInProfileAdmissionStatus FirmwareAdmissionStatus => _builtInFirmwareSource;

    internal IVendorOptionsSession CreateVendorOptionsSession(ActiveSessionSnapshot session)
    {
        (IReadOnlyList<VendorChoice> vendors, IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities) =
            ReadVendorOptions(session.SelectedRouteId);
        CompositionPlan? plan = session.ExactCapability?.CompiledComposition.Plan;
        VendorOptionsSession options = new(session.SelectedIc, session.WorkflowId, vendors, capabilities,
            (fileName, intent) =>
            {
                (VendorFooterDefinition? footer, CompositionRefusal? refusal) =
                    AcceptedSessionCompositionExecution.ResolveVendorFooter(session.SelectedRouteId,
                        session.ExactCapability!.CompiledComposition, intent, Compiler.DynamicCompiler.Value);
                // The vendor-options port returns only a name; the run itself returns this refusal.
                return VendorFooterOutputNaming.Apply(fileName,
                    footer ?? throw new InvalidOperationException(refusal!.Message));
            },
            plan?.AddressSpaces.Single(space => space.AddressSpaceId == plan.OutputSpaceId).Length);
        // A route that declares no vendor cannot append the footer that its Merge input carries.
        options.SetBaseFooter(session.ReferenceFooter ??
            (session.MergeOutputFooter is { } input && vendors.Any(vendor => vendor.Id == input.VendorId) ? input : null));
        return options;
    }

    // The sole production selection point; a refusal must never choose V2.
    internal static IBuiltInFirmwareSource CreateBuiltInFirmwareSource()
    {
        return IcBuiltInFirmwareSource.Instance;
    }

    internal static CanonicalCapabilityCatalogSource CreateCanonicalCapabilityCatalogSource(
        IBuiltInFirmwareSource firmwareSource, Func<CanonicalCapabilityPolicySnapshot>? loadPolicy)
    {
        BuiltInFirmwareCatalogBindings bindings = firmwareSource.CreateDeferredCatalogBindings();
        return new CanonicalCapabilityCatalogSource(loadPolicy is null ? bindings : bindings with { LoadPolicy = loadPolicy });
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
