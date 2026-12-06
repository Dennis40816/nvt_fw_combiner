using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (CompositionHostServices.TryHandleRuntimeTrustProbe(args, Console.Out, out int probeExitCode))
        {
            return probeExitCode;
        }
        if (CompositionHostServices.TryHandleProfileCatalogProbe(args, Console.Out, out int catalogProbeExitCode))
        {
            return catalogProbeExitCode;
        }

        string? managedRoot;
        string? statePath;
        bool registryLocatorSupplied;
        string? registryLocator;
        string[] remaining;
        try
        {
            (managedRoot, statePath, registryLocatorSupplied, registryLocator, remaining) =
                ParseManagedHostOptions(args);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 64;
        }
        IReadOnlyList<string> updateSourceRegistryPaths = UpdateSourceRegistryLocator.ResolveAll(
            registryLocatorSupplied,
            registryLocator,
            Environment.GetEnvironmentVariable);
        using IInheritedManagedProcessLifetimeCapture lifetime =
            CompositionHostServices.CaptureInheritedManagedProcessLifetime(
                statePath,
                managedRoot is not null || statePath is not null);
        using InheritedPipeApplicationReadySignal applicationReady =
            CompositionHostServices.CaptureInheritedApplicationReadySignal();
        ManagedImmutableBootstrapIdentity? bootstrapIdentity =
            CompositionHostServices.CaptureInheritedManagedBootstrapIdentity(lifetime.Outcome);
        if (lifetime.Outcome == InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)
        {
            return 22;
        }

        try
        {
            string localStateDirectory = CompositionHostServices.ResolveCurrentUserLocalStateDirectory();
            return DesktopApplication.Run(
                () => CreatePresentationHostServices(
                    managedRoot,
                    statePath,
                    bootstrapIdentity,
                    updateSourceRegistryPaths,
                    applicationReady,
                    localStateDirectory),
                CompositionHostServices.CreateLocalFileStore(),
                localStateDirectory,
                remaining,
                GetCaptureProtectedInputs(remaining, statePath,
                    registryLocatorSupplied || !string.IsNullOrWhiteSpace(
                        Environment.GetEnvironmentVariable(UpdateSourceRegistryLocator.EnvironmentVariableName)),
                    updateSourceRegistryPaths));
        }
        catch (Exception exception) when (remaining.Any(static arg =>
            arg == "--capture" || arg.StartsWith("--capture=", StringComparison.Ordinal)))
        {
            Console.Error.WriteLine($"startup request '{string.Join(" ", remaining)}': {exception.Message}");
            return 70;
        }
    }

    internal static IReadOnlyList<string> GetCaptureProtectedInputs(
        string[] args, string? statePath, bool registryOverrideSupplied, IReadOnlyList<string> registryPaths)
    {
        return args.Any(static arg => arg == "--capture" || arg.StartsWith("--capture=", StringComparison.Ordinal))
            ? [statePath ?? JsonVersionManagerStateStore.GetDefaultPath(),
                .. (registryOverrideSupplied ? registryPaths : []).Where(static path =>
                    !Uri.TryCreate(path, UriKind.Absolute, out Uri? uri) || uri.IsFile)]
            : [];
    }

    private static PresentationHostServices CreatePresentationHostServices(
        string? managedRoot,
        string? statePath,
        ManagedImmutableBootstrapIdentity? bootstrapIdentity,
        IReadOnlyList<string> updateSourceRegistryPaths,
        IApplicationReadySignal applicationReadySignal,
        string localStateDirectory)
    {
        var host = CompositionHostServices.Create(localStateDirectory);
        ManagedAppVersion appVersion = ManagedAppVersion.FromAssembly(typeof(DesktopApplication).Assembly);
        IVersionManagementExperience versionManagement =
            CompositionHostServices.CreateVersionManagementExperience(
                appVersion.ToString(),
                managedRoot,
                statePath,
                updateSourceRegistryPaths);
        return new PresentationHostServices(
            new PresentationCompositionServices(
                host.CompositionCapabilityExperience,
                host.StandardMergeAuthoring,
                host.AbMergeAuthoring,
                host.GeneralAuthoring,
                host.CtrlRamAuthoring,
                host.FirmwareInspectionExperience,
                host.CompositionOutputNaming,
                host.CompositionExecution),
            CompositionHostServices.CreateFileRevealService(),
            host.CanonicalSupportMatrixQuery,
            host.CreateSystemInformationService(DesktopApplication.InformationalVersion),
            CompositionHostServices.CreateSystemDiagnosticsExporter(),
            host.RawBinaryEditorFileSessions,
            host.CanonicalCatalogLoader,
            host.ExternalEnvironmentLoader,
            host.LocalFiles,
            host.LocalStateDirectory,
            versionManagement,
            CompositionHostServices.CreateManagedApplicationStartupCoordinator(
                appVersion.ToString(),
                versionManagement,
                applicationReadySignal),
            CompositionHostServices.CreateStableLauncherHandoff(
                managedRoot,
                statePath,
                bootstrapIdentity),
            host.GetEventBufferFormatConfigurationAsync,
            host.GetToolchainRuntimeConfigurationAsync,
            userScriptCatalog: host.UserScriptCatalog,
            userScriptInterpreterSettings: host.UserScriptInterpreterSettings);
    }

    private static (
        string? ManagedRoot,
        string? StatePath,
        bool RegistryLocatorSupplied,
        string? RegistryLocator,
        string[] Remaining) ParseManagedHostOptions(
        string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? managedRoot = null;
        string? statePath = null;
        bool registryLocatorSupplied = false;
        string? registryLocator = null;
        var remaining = new List<string>();
        for (int index = 0; index < args.Length; index++)
        {
            string option = args[index];
            if (option is not (
                "--managed-root" or
                "--state-path" or
                "--update-source-registry-path"))
            {
                remaining.Add(option);
                continue;
            }
            string value = index + 1 < args.Length &&
                !args[index + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[++index]
                : throw new ArgumentException($"{option} requires a value.", nameof(args));
            if (option == "--managed-root")
            {
                managedRoot = Path.GetFullPath(value);
            }
            else if (option == "--state-path")
            {
                statePath = Path.GetFullPath(value);
            }
            else
            {
                _ = Path.GetFullPath(value);
                registryLocatorSupplied = true;
                registryLocator = value;
            }
        }
        return (managedRoot, statePath, registryLocatorSupplied, registryLocator, [.. remaining]);
    }
}
