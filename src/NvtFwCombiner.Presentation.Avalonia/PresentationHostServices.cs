using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>One immutable desktop dependency graph created at the executable boundary.</summary>
public sealed class PresentationHostServices
{
    /// <summary>Creates the legacy host graph when managed version services are not available.</summary>
    public PresentationHostServices(
        PresentationCompositionServices composition,
        IFileRevealService fileReveal,
        ICanonicalSupportMatrixQuery supportMatrix,
        ISystemInformationService systemInformation,
        ISystemDiagnosticsExporter systemDiagnosticsExporter,
        IRawBinaryEditorFileSessionFactory rawBinaryEditorFileSessions,
        ICanonicalCapabilityCatalogLoader canonicalCatalogLoader,
        IExternalProcessorEnvironmentLoader externalEnvironmentLoader,
        ILocalFileStore localFiles,
        string localStateDirectory,
        IIcFileStateSession? icFileStateSession = null,
        IVendorOptionsSession? vendorOptionsSession = null)
        : this(
            composition,
            fileReveal,
            supportMatrix,
            systemInformation,
            systemDiagnosticsExporter,
            rawBinaryEditorFileSessions,
            canonicalCatalogLoader,
            externalEnvironmentLoader,
            localFiles,
            localStateDirectory,
            versionManagement: null,
            managedApplicationStartup: null,
            stableLauncherHandoff: null,
            eventBufferFormatConfigurationSessionFactory: null,
            icFileStateSession: icFileStateSession,
            vendorOptionsSession: vendorOptionsSession)
    {
    }

    /// <summary>Creates the immutable Application and platform services consumed by Presentation.</summary>
    public PresentationHostServices(
        PresentationCompositionServices composition,
        IFileRevealService fileReveal,
        ICanonicalSupportMatrixQuery supportMatrix,
        ISystemInformationService systemInformation,
        ISystemDiagnosticsExporter systemDiagnosticsExporter,
        IRawBinaryEditorFileSessionFactory rawBinaryEditorFileSessions,
        ICanonicalCapabilityCatalogLoader canonicalCatalogLoader,
        IExternalProcessorEnvironmentLoader externalEnvironmentLoader,
        ILocalFileStore localFiles,
        string localStateDirectory,
        IVersionManagementExperience? versionManagement,
        IManagedApplicationStartupCoordinator? managedApplicationStartup,
        IStableLauncherHandoff? stableLauncherHandoff,
        Func<CancellationToken, Task<IEventBufferFormatConfigurationSession>>? eventBufferFormatConfigurationSessionFactory = null,
        Func<CancellationToken, Task<IToolchainRuntimeConfigurationSession>>? toolchainRuntimeConfigurationSessionFactory = null,
        IIcFileStateSession? icFileStateSession = null,
        IUserScriptCatalog? userScriptCatalog = null,
        IUserScriptInterpreterSettingsRepository? userScriptInterpreterSettings = null,
        IIcFileEditor? icFileEditor = null,
        IVendorOptionsSession? vendorOptionsSession = null)
    {
        Composition = composition ?? throw new ArgumentNullException(nameof(composition));
        FileReveal = fileReveal ?? throw new ArgumentNullException(nameof(fileReveal));
        SupportMatrix = supportMatrix ?? throw new ArgumentNullException(nameof(supportMatrix));
        SystemInformation = systemInformation ?? throw new ArgumentNullException(nameof(systemInformation));
        SystemDiagnosticsExporter = systemDiagnosticsExporter ??
            throw new ArgumentNullException(nameof(systemDiagnosticsExporter));
        RawBinaryEditorFileSessions = rawBinaryEditorFileSessions ??
            throw new ArgumentNullException(nameof(rawBinaryEditorFileSessions));
        CanonicalCatalogLoader = canonicalCatalogLoader ??
            throw new ArgumentNullException(nameof(canonicalCatalogLoader));
        ExternalEnvironmentLoader = externalEnvironmentLoader ??
            throw new ArgumentNullException(nameof(externalEnvironmentLoader));
        LocalFiles = localFiles ?? throw new ArgumentNullException(nameof(localFiles));
        ArgumentException.ThrowIfNullOrWhiteSpace(localStateDirectory);
        LocalStateDirectory = localStateDirectory;
        VersionManagement = versionManagement;
        ManagedApplicationStartup = managedApplicationStartup;
        StableLauncherHandoff = stableLauncherHandoff;
        EventBufferFormatConfigurationSessionFactory = eventBufferFormatConfigurationSessionFactory;
        ToolchainRuntimeConfigurationSessionFactory = toolchainRuntimeConfigurationSessionFactory;
        IcFileStateSession = icFileStateSession;
        VendorOptionsSession = vendorOptionsSession;
        UserScriptCatalog = userScriptCatalog;
        UserScriptInterpreterSettings = userScriptInterpreterSettings;
        IcFileEditor = icFileEditor;
    }

    internal PresentationCompositionServices Composition { get; }

    internal IIcFileStateSession? IcFileStateSession { get; }

    internal IVendorOptionsSession? VendorOptionsSession { get; }

    internal IFileRevealService FileReveal { get; }

    internal ICanonicalSupportMatrixQuery SupportMatrix { get; }

    internal ISystemInformationService SystemInformation { get; }

    internal ISystemDiagnosticsExporter SystemDiagnosticsExporter { get; }

    internal IRawBinaryEditorFileSessionFactory RawBinaryEditorFileSessions { get; }

    internal ICanonicalCapabilityCatalogLoader CanonicalCatalogLoader { get; }

    internal IExternalProcessorEnvironmentLoader ExternalEnvironmentLoader { get; }

    internal ILocalFileStore LocalFiles { get; }

    /// <summary>Gets the host-composed directory for report history and shell preferences.</summary>
    internal string LocalStateDirectory { get; }

    internal IVersionManagementExperience? VersionManagement { get; }

    internal IManagedApplicationStartupCoordinator? ManagedApplicationStartup { get; }

    internal IStableLauncherHandoff? StableLauncherHandoff { get; }

    /// <summary>Creates the host-scoped configuration session only when its Settings surface is opened.</summary>
    internal Func<CancellationToken, Task<IEventBufferFormatConfigurationSession>>? EventBufferFormatConfigurationSessionFactory { get; }
    internal Func<CancellationToken, Task<IToolchainRuntimeConfigurationSession>>? ToolchainRuntimeConfigurationSessionFactory { get; }

    internal IUserScriptCatalog? UserScriptCatalog { get; }
    internal IUserScriptInterpreterSettingsRepository? UserScriptInterpreterSettings { get; }

    internal IIcFileEditor? IcFileEditor { get; }
}
