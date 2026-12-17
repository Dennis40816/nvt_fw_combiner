using System.Reflection;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

/// <summary>Runs the command-line application through the production composition services.</summary>
public static partial class CliApplication
{
    internal const int Success = 0;
    internal const int CompositionFailed = 1;
    internal const int UsageError = 64;
    internal const int SoftwareError = 70;

    /// <summary>Runs one command-line invocation and returns the process exit code.</summary>
    public static Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        return RunAsync(
            args,
            output,
            error,
            CompositionHostServices.ResolveCurrentUserLocalStateDirectory,
            cancellationToken);
    }

    /// <summary>Runs one invocation whose host graph resolves its local-state directory only when it is composed.</summary>
    internal static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        Func<string> localStateDirectory,
        CancellationToken cancellationToken,
        string? versionManagerStatePath = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(localStateDirectory);
        if (args is ["--version"] or ["version"])
        {
            await output.WriteLineAsync(Version).ConfigureAwait(false);
            return Success;
        }

        if (args.Length == 0 || args.Contains("--help", StringComparer.Ordinal))
        {
            await WriteUsageAsync(output, args is ["run", "--help"] ? "run" : null).ConfigureAwait(false);
            return args.Length == 0 ? UsageError : Success;
        }

        if (args[0] == ExperienceIds.DpReplace)
        {
            await error.WriteLineAsync("error: cli.retired-experience: DP Replace is retired.")
                .ConfigureAwait(false);
            return UsageError;
        }

        try
        {
            string[] tail = args[1..];
            if (args[0] == "version-self-test")
            {
                return await RunVersionSelfTestCommandAsync(
                    tail,
                    output,
                    error,
                    locators => CompositionHostServices.CreateVersionManagementExperience(
                        ManagedAppVersion.FromAssembly(typeof(CliApplication).Assembly).ToString(),
                        managedRoot: null,
                        statePath: versionManagerStatePath,
                        updateSourceRegistryPaths: locators),
                    cancellationToken).ConfigureAwait(false);
            }

            var host = CompositionHostServices.Create(localStateDirectory());
            var services = new CliCompositionServices(
                host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
                host.StandardMergeAuthoring, host.AbMergeAuthoring,
                host.CtrlRamAuthoring,
                host.GeneralAuthoring, host.CompositionOutputNaming, host.CompositionExecution, host.ReadVendorOptions);

            _ = await host.ExternalEnvironmentLoader.LoadToCompletionAsync(
                progress: null,
                cancellationToken).ConfigureAwait(false);
            Task<int> command = args[0] switch
            {
                "doctor" when tail.Length == 0 => RunDoctorAsync(host.CreateSystemInformationService(Version), output, cancellationToken),
                "workflows" => RunWorkflowsAsync(services.Capabilities, services.CtrlRamAuthoring, tail, output, error),
                "profiles" => RunProfilesAsync(services.Capabilities, tail, output, error),
                ExperienceIds.StandardMerge => RunStandardMergeAsync(
                    services, host.LocalFiles, tail, output, error, cancellationToken),
                ExperienceIds.AbMerge => AbMergeCliCommandHandler.RunAsync(
                    services, host.LocalFiles, tail, output, error, cancellationToken),
                ExperienceIds.GeneralMerge => MergeCliCommandHandler.RunAsync(
                    services, host.UserScriptRunPreparation, tail, output, error, cancellationToken),
                "run" => SavedRuleCliCommandHandler.BuildAsync(services, host.UserScriptRunPreparation, tail, output, error, cancellationToken),
                "saved-rule" => SavedRuleCliCommandHandler.RunAsync(services.SavedRuleAuthoring, tail, output, error, cancellationToken),
                ExperienceIds.CtrlRamReplace => ReplaceCliCommandHandler.RunAsync(
                    services, host.LocalFiles, tail, output, error, cancellationToken),
                _ => UnknownCommandAsync(args[0], error),
            };
            return await command.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await error.WriteLineAsync("error: operation canceled").ConfigureAwait(false);
            return SoftwareError;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            await error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return SoftwareError;
        }
    }

    internal static async Task<int> RunDoctorAsync(
        ISystemInformationService diagnostics,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(output);
        SystemInformationSnapshot snapshot = diagnostics.Refresh(
            reloadCatalog: true,
            cancellationToken);
        await output.WriteLineAsync($"Catalog state: {snapshot.CatalogState}").ConfigureAwait(false);
        await output.WriteLineAsync($"CLI assembly version: {Version}").ConfigureAwait(false);
        foreach (ActionableSystemDiagnostic diagnostic in snapshot.ActiveDiagnostics)
        {
            await output.WriteLineAsync(
                $"[{diagnostic.Category}] {diagnostic.Message} Action: {diagnostic.Action}")
                .ConfigureAwait(false);
        }

        return snapshot.IsBuildBlocked ? CompositionFailed : Success;
    }

    private static string Version => (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly())
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion ??
        (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version?.ToString() ??
        "unknown";
}
