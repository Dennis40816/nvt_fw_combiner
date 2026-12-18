using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Consumes the inherited lifetime under NFC's exact process protocol.</summary>
public static class InheritedManagedProcessLifetime
{
    internal const string JobNamePrefix = @"Local\NvtFwCombiner.ManagedTree";
    internal const string ContextEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_CONTEXT";
    internal const string HandleEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_HANDLE";
    internal const string JobEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_JOB";
    internal const string StatePathEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_STATE_PATH";
    internal const string KindEnvironment = "NVT_FW_COMBINER_PROCESS_LIFETIME_KIND";
    internal const string ApplicationSuffix = ".application-lifetime.v1.lock";
    internal const string LauncherSuffix = ".launcher-lifetime.v1.lock";
    internal const string BootstrapSuffix = ".bootstrap-lifetime.v1.lock";
    internal const string BootstrapIdentityEnvironment = "NVT_FW_COMBINER_ROOT_BOOTSTRAP_IDENTITY";
    internal const string LauncherReadyPipeHandleEnvironment = "NVT_FW_COMBINER_LAUNCHER_READY_PIPE_HANDLE";
    internal const string ExpectedLauncherReadyEnvironment = "NVT_FW_COMBINER_EXPECTED_LAUNCHER_READY";
    internal const string BootstrapAdmissionPipeHandleEnvironment = "NVT_FW_COMBINER_BOOTSTRAP_ADMISSION_PIPE_HANDLE";
    internal const string BootstrapStartContextEnvironment = "NVT_FW_COMBINER_BOOTSTRAP_START_CONTEXT";
    internal const string BootstrapStartHandleEnvironment = "NVT_FW_COMBINER_BOOTSTRAP_START_PIPE_HANDLE";

    internal static Nvt.Core.Launcher.Contracts.LauncherProtocolNames ProtocolNames { get; } = new(
        AnonymousPipeManagedApplicationProcess.ReadyPipeHandleEnvironment,
        AnonymousPipeManagedApplicationProcess.ExpectedVersionEnvironment,
        LauncherReadyPipeHandleEnvironment,
        ExpectedLauncherReadyEnvironment,
        BootstrapAdmissionPipeHandleEnvironment,
        BootstrapStartContextEnvironment,
        BootstrapStartHandleEnvironment,
        ContextEnvironment,
        HandleEnvironment,
        JobEnvironment,
        StatePathEnvironment,
        KindEnvironment,
        BootstrapIdentityEnvironment);

    internal static Nvt.Core.Launcher.Transport.ManagedLifetimeProtocol Protocol { get; } = new(ProtocolNames, JobNamePrefix);

    private static readonly Nvt.Core.Launcher.Transport.InheritedManagedProcessLifetime Lifetime =
        new(ProtocolNames, JobNamePrefix);

    /// <summary>Reports whether any lifetime field advertises a managed parent context.</summary>
    public static bool IsContextAdvertised()
    {
        return Lifetime.IsContextAdvertised();
    }

    /// <summary>Reports whether the Desktop READY channel advertises managed startup.</summary>
    public static bool IsApplicationReadyContextAdvertised()
    {
        return Lifetime.IsApplicationReadyContextAdvertised();
    }

    /// <summary>Captures and classifies the inherited lifetime context.</summary>
    public static IInheritedManagedProcessLifetimeCapture Capture(
        string? statePath,
        ManagedProcessLifetimeKind kind,
        bool managedContextAdvertised)
    {
        return new CaptureResult(Lifetime.Capture(
            statePath, (Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind)kind, managedContextAdvertised));
    }

    /// <summary>Captures and clears exact inherited Bootstrap authority using NFC's product protocol.</summary>
    internal static ManagedImmutableBootstrapIdentity? CaptureBootstrapIdentity()
    {
        Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity? identity = CoreExperienceTranslation.BootstrapIdentityContext.CaptureAndClear(
            Environment.GetEnvironmentVariable, Environment.SetEnvironmentVariable);
        return identity is null ? null : CoreExperienceTranslation.ToNfc(identity);
    }

    private sealed class CaptureResult(
        Nvt.Core.Launcher.Transport.IInheritedManagedProcessLifetimeCapture capture) : IInheritedManagedProcessLifetimeCapture
    {
        public InheritedManagedProcessLifetimeOutcome Outcome => (InheritedManagedProcessLifetimeOutcome)capture.Outcome;

        public void Dispose()
        {
            capture.Dispose();
        }
    }
}
