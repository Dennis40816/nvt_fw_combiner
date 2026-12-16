using System.Text.Json;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>Setup and release guidance use the accepted startup guard.</summary>
    [Fact]
    public void LauncherReleaseGuidanceMatchesStartupGuard()
    {
        const string guard = "60-second anti-hang guard";
        Assert.Contains(guard, ReadText("docs/adr/0094-launcher-startup-waits.md"), StringComparison.Ordinal);
        Assert.Contains(guard, ReadText("docs/contracts/managed-setup-v1.md"), StringComparison.Ordinal);
        Assert.Contains(guard, ReadText("docs/ci/release-package.md"), StringComparison.Ordinal);
    }

    /// <summary>Every production child start crosses the one Platform containment gate.</summary>
    [Fact]
    public void ProductionProcessStartsAreOwnedOnlyByPlatformGate()
    {
        string transport = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedProcessTransport.cs");
        string app = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedApplicationProcess.cs");
        string launcher = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs");
        string bootstrap = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs");
        string external = ReadText(
            "src/NvtFwCombiner.Infrastructure/ExternalTools/ExternalProcessorEnvironmentLoader.cs");
        string explorer = ReadText(
            "src/NvtFwCombiner.Infrastructure/Shell/WindowsExplorerFileRevealService.cs");

        AssertContainsAll(transport, "using Nvt.Core.Processes;",
            "ProcessLaunchGate.StartContained(startInfo, inheritedHandles, validateImmediatelyBeforeStart)");
        Assert.Contains("using Nvt.Core.Processes;", explorer, StringComparison.Ordinal);
        Assert.Contains("using Nvt.Core.Processes;", external, StringComparison.Ordinal);
        AssertDoesNotContainAny(ReadProductionSources(), "class ProcessLaunchGate", "class WindowsContainedProcessStarter",
            "class SystemExternalProcessRunner", "class ExternalProcessStartInfo", "class BoundedProcessOutputReader");
        AssertContainsAll(app, "using CoreProcess = Nvt.Core.Launcher.Transport.AnonymousPipeManagedApplicationProcess;",
            "_process.StartUntilReadyAsync(", "new CoreExperienceDependencies.ExecutableLease(executableLease)");
        AssertDoesNotContainAny(app, "ProcessStartInfo", "StartCoreAsync", "ReadReadyAsync",
            "Task.WhenAny", "ManagedStartDeadline", "ManagedProcessTransport.StartContained(");
        Assert.Equal(1, CountOccurrences(launcher, "ManagedProcessTransport.StartContained("));
        AssertContainsAll(bootstrap, "using CoreHandoff = Nvt.Core.Launcher.Transport.StableLauncherHandoff;",
            "_handoff.TryStartLauncherAsync(", "_handoff.StartAsync(");
        AssertDoesNotContainAny(bootstrap, "ProcessStartInfo", "ManagedProcessTransport.StartContained(",
            "class ImmutableBootstrapProcessLaunch", "Task.Run", "Task.WhenAny");
        Assert.Equal(1, CountOccurrences(external, "SystemExternalProcessRunner runner = new("));
        Assert.Equal(1, CountOccurrences(explorer, "ProcessLaunchGate.Start("));

        string sourceRoot = Path.Combine(Root.FullName, "src");
        var rawOwners = new List<string>();
        foreach (string path in Directory.EnumerateFiles(
                     sourceRoot,
                     "*.cs",
                     SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root.FullName, path).Replace('\\', '/');
            string source = File.ReadAllText(path);
            if (RawProcessStartPattern().IsMatch(source))
            {
                rawOwners.Add($"{relative}: Process.Start");
            }
            if (source.Contains("WindowsContainedProcessStarter.Start", StringComparison.Ordinal))
            {
                rawOwners.Add($"{relative}: WindowsContainedProcessStarter.Start");
            }
            if (RawProcessConstructionPattern().IsMatch(source))
            {
                rawOwners.Add($"{relative}: new Process");
            }
            if (RawCreateProcessPattern().IsMatch(source) || RawCreateProcessEntryPointPattern().IsMatch(source))
            {
                rawOwners.Add($"{relative}: CreateProcess");
            }
        }
        Assert.Empty(rawOwners);
    }

    [GeneratedRegex(
        @"\b(?:(?:global::)?System\.Diagnostics\.)?Process\s*\.\s*Start\s*\(",
        RegexOptions.CultureInvariant)]
    private static partial Regex RawProcessStartPattern();

    [GeneratedRegex(
        @"\bnew\s+(?:(?:global::)?System\.Diagnostics\.)?Process\s*(?:\(|\{)",
        RegexOptions.CultureInvariant)]
    private static partial Regex RawProcessConstructionPattern();

    [GeneratedRegex(@"\bCreateProcess(?:W|A)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex RawCreateProcessPattern();

    [GeneratedRegex(
        "\\bEntryPoint\\s*=\\s*\"CreateProcess(?:W|A)?\"",
        RegexOptions.CultureInvariant)]
    private static partial Regex RawCreateProcessEntryPointPattern();

    /// <summary>The public Launcher remains a thin host over the single Bootstrap graph.</summary>
    [Fact]
    public void DistributionLauncherUsesOneBootstrapOwnedCompositionGraph()
    {
        string solution = ReadText("NvtFwCombiner.slnx");
        string project = ReadText(
            "src/NvtFwCombiner.DistributionLauncher/NvtFwCombiner.DistributionLauncher.csproj");
        string program = ReadText("src/NvtFwCombiner.DistributionLauncher/Program.cs");
        string host = ReadText(
            "src/NvtFwCombiner.Bootstrap/ManagedDistributionLauncherHostServices.cs");
        string payloadSource = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedDistributionLauncherRuntime.cs");
        string handoff = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs");

        AssertContainsAll(
            solution,
            "src/NvtFwCombiner.DistributionLauncher/NvtFwCombiner.DistributionLauncher.csproj");
        AssertContainsAll(
            project,
            "<OutputType>WinExe</OutputType>",
            "NvtFwCombiner.Bootstrap",
            "<PackageReference Include=\"Avalonia\" />",
            "<PackageReference Include=\"Avalonia.Desktop\" />",
            "<PackageReference Include=\"Avalonia.Fonts.Inter\" />",
            "<PackageReference Include=\"Avalonia.Themes.Fluent\" />",
            "Link=\"Styles\\ThemeTokens.axaml\"",
            "Link=\"Assets\\AppIcon.ico\"",
            "NvtFwCombiner.DistributionLauncher.Payload.managed-setup-payload-admission.v1.json",
            "NvtFwCombiner.DistributionLauncher.Payload.NvtFwCombiner.Bootstrap.exe");
        AssertDoesNotContainAny(
            project,
            "NvtFwCombiner.VersionManagement.Infrastructure\\",
            "NvtFwCombiner.Presentation.Avalonia.csproj",
            "NvtFwCombiner.Desktop");
        Assert.Equal(4, CountOccurrences(project, "<PackageReference Include="));
        AssertContainsAll(
            program,
            "ManagedDistributionLauncherHostServices.Create()",
            ".RunAsync(lifetime.Token, checking.SetResult)",
            "App.ConfigureAndRun(result",
            "DistributionLauncherExitCode");
        AssertDoesNotContainAny(
            program,
            "UpdateSourceRegistryLocator",
            "FileSystemUpdateCatalogSource",
            "FileSystemManagedVersionRepository",
            "JsonVersionManagerStateStore");
        string window = ReadText(
            "src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs");
        string windowXaml = ReadText(
            "src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml");
        AssertContainsAll(
            window,
            ".PrepareAsync(_candidateRoot, _lifetime.Token)",
            ".InstallAndLaunchAsync(installation, _lifetime.Token, progress)",
            ".DiagnoseAsync(_lifetime.Token)",
            ".ExecuteAsync(",
            "result.RefreshedHost?.Setup is { } refreshedSetup");
        AssertDoesNotContainAny(
            window,
            "UpdateSourceRegistryLocator",
            "FileSystemUpdateCatalogSource",
            "FileSystemManagedVersionRepository",
            "JsonVersionManagerStateStore",
            "Process.Start");
        AssertContainsAll(
            windowXaml,
            "x:Name=\"InstallLocationField\"",
            "x:Name=\"EditLocationButton\"",
            "Classes=\"launcher-icon\"");
        AssertContainsAll(
            host,
            "Environment.ProcessPath",
            "Assembly.GetEntryAssembly()",
            "UpdateSourceRegistryLocator.ResolveAll(",
            "new JsonVersionManagerStateStore(",
            "new FileSystemManagedInstallationRootProbe()",
            "new EmbeddedManagedDistributionPayloadSource(",
            "new VersionManagementExperience(",
            "new FileSystemManagedFirstInstallationRootMaterializer()",
            "new StableLauncherHandoff(",
            "ManagedLauncherEntryOutcome.SetupRequired ? SetupExperience : null");
        AssertDoesNotContainAny(
            host,
            "JsonDocument",
            "JsonSerializer",
            "SHA256",
            "MemoryStream",
            ".CopyTo(",
            "Task.Run",
            "CancellationTokenSource",
            "File.ReadAllBytes",
            "File.ReadAllText");
        Assert.Equal(
            1,
            CountOccurrences(payloadSource, "public EmbeddedManagedDistributionPayloadSource("));
        Assert.Contains(
            "internal EmbeddedManagedDistributionPayloadSource(",
            payloadSource,
            StringComparison.Ordinal);
        Assert.Contains(
            "_handoff = new(Product, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, 128,",
            handoff,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "PathComparer.Equals(requestedRoot, _managedRoot)",
            handoff,
            StringComparison.Ordinal);
    }

    /// <summary>The immutable trust anchor is separate from every version-scoped launcher payload.</summary>
    [Fact]
    public void LauncherBootstrapUsesOneWayVersionManagementDependencies()
    {
        string solution = ReadText("NvtFwCombiner.slnx");
        string bootstrapProject = ReadText(
            "src/NvtFwCombiner.LauncherBootstrap/NvtFwCombiner.LauncherBootstrap.csproj");
        string bootstrapProgram = ReadText("src/NvtFwCombiner.LauncherBootstrap/Program.cs");
        string launcherProgram = ReadText("src/NvtFwCombiner.Launcher/Program.cs");
        string bootstrapParser = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs");
        string desktopProgram = ReadText("src/NvtFwCombiner.Desktop/Program.cs");
        string composition = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs");
        string contracts = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapContracts.cs");
        string bootstrapRuntime = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BootstrapStartupProtocol.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/LauncherBootstrapRuntime.cs");

        AssertContainsAll(
            solution,
            "src/NvtFwCombiner.LauncherBootstrap/NvtFwCombiner.LauncherBootstrap.csproj");
        AssertContainsAll(
            bootstrapProject,
            "<AssemblyName>NvtFwCombiner.LauncherBootstrap</AssemblyName>",
            "NvtFwCombiner.VersionManagement.Infrastructure");
        AssertDoesNotContainAny(
            bootstrapProject,
            "NvtFwCombiner.Desktop",
            "NvtFwCombiner.Launcher\\NvtFwCombiner.Launcher.csproj",
            "PackageReference");
        AssertContainsAll(
            bootstrapProgram,
            "LauncherBootstrapLaunchOptions.Parse(args, AppContext.BaseDirectory)",
            "LauncherBootstrapRuntime.RunEntryAsync");
        AssertDoesNotContainAny(
            bootstrapProgram,
            "LauncherBootstrapStartupContext",
            "CaptureStartup",
            "WaitForStartAsync");
        AssertContainsAll(
            bootstrapRuntime,
            "using LauncherBootstrapStartupContext startup = CaptureStartup(statePath)",
            "startup.WaitForStartAsync(cancellationToken)",
            "RunCoreAsync(managedRoot, statePath, startup, cancellationToken)");
        Assert.True(
            bootstrapRuntime.IndexOf("CaptureStartup(statePath)", StringComparison.Ordinal) <
            bootstrapRuntime.IndexOf("startup.WaitForStartAsync(cancellationToken)", StringComparison.Ordinal));
        Assert.True(
            bootstrapRuntime.IndexOf("startup.WaitForStartAsync(cancellationToken)", StringComparison.Ordinal) <
            bootstrapRuntime.IndexOf("RunCoreAsync(managedRoot, statePath, startup, cancellationToken)", StringComparison.Ordinal));
        AssertContainsAll(
            bootstrapRuntime,
            "JsonVersionManagerStateStore.GetDefaultPath()",
            "--state-path",
            "ManagedProcessLifetimeKind.Bootstrap",
            "BootstrapStartGate.Capture()",
            "BootstrapAdmissionSignal.Capture()",
            "TryAcquireWriteLeaseAsync",
            "ManagedLauncherEntryCoordinator.StartupHangGuard");
        Assert.True(
            bootstrapParser.IndexOf("JsonVersionManagerStateStore.GetDefaultPath()", StringComparison.Ordinal) >
            bootstrapParser.IndexOf("for (int index = 0; index < args.Length; index++)", StringComparison.Ordinal));
        Assert.True(
            launcherProgram.IndexOf("JsonVersionManagerStateStore.GetDefaultPath()", StringComparison.Ordinal) >
            launcherProgram.IndexOf("for (int index = 0; index < args.Length; index++)", StringComparison.Ordinal));
        Assert.True(
            bootstrapRuntime.IndexOf("ManagedProcessLifetimeKind.Bootstrap", StringComparison.Ordinal) <
            bootstrapRuntime.IndexOf("BootstrapStartGate.Capture()", StringComparison.Ordinal));
        Assert.True(
            bootstrapRuntime.IndexOf("BootstrapStartGate.Capture()", StringComparison.Ordinal) <
            bootstrapRuntime.IndexOf("new ManagedVersionSeedBootstrapper(", StringComparison.Ordinal));
        AssertContainsAll(
            launcherProgram,
            "InheritedManagedProcessLifetime.Capture(",
            "ManagedProcessLifetimeKind.Launcher",
            "CaptureNestedReadyContext()",
            "InvalidInheritedContext",
            "AnonymousPipeManagedApplicationProcess(statePath)",
            "ReportNestedReadyAsync",
            "return 16");
        Assert.True(
            launcherProgram.IndexOf("CaptureNestedReadyContext()", StringComparison.Ordinal) <
            launcherProgram.IndexOf("new AnonymousPipeManagedApplicationProcess", StringComparison.Ordinal));
        Assert.DoesNotContain(
            "NVT_FW_COMBINER_EXPECTED_LAUNCHER_READY",
            launcherProgram,
            StringComparison.Ordinal);
        AssertContainsAll(
            bootstrapRuntime,
            "new ManagedVersionSeedBootstrapper(",
            "new LauncherBootstrapCoordinator(");
        Assert.True(
            bootstrapRuntime.IndexOf("new ManagedVersionSeedBootstrapper(", StringComparison.Ordinal) <
            bootstrapRuntime.IndexOf("new LauncherBootstrapCoordinator(", StringComparison.Ordinal));
        Assert.DoesNotContain("ManagedVersionSeedBootstrapper", launcherProgram, StringComparison.Ordinal);
        AssertContainsAll(
            desktopProgram,
            "CaptureInheritedManagedProcessLifetime(",
            "CaptureInheritedManagedBootstrapIdentity(lifetime.Outcome)",
            "ParseManagedHostOptions(args)",
            "--update-source-registry-path",
            "UpdateSourceRegistryLocator.ResolveAll(",
            "Environment.GetEnvironmentVariable",
            "CreateVersionManagementExperience");
        Assert.True(
            desktopProgram.IndexOf("UpdateSourceRegistryLocator.ResolveAll(", StringComparison.Ordinal) <
            desktopProgram.IndexOf("CreateVersionManagementExperience(", StringComparison.Ordinal));
        Assert.DoesNotContain("SetEnvironmentVariable", desktopProgram, StringComparison.Ordinal);
        Assert.True(
            desktopProgram.IndexOf("ParseManagedHostOptions(args)", StringComparison.Ordinal) <
            desktopProgram.IndexOf("CaptureInheritedManagedProcessLifetime(", StringComparison.Ordinal));
        Assert.True(
            desktopProgram.IndexOf("CaptureInheritedManagedProcessLifetime(", StringComparison.Ordinal) <
            desktopProgram.IndexOf("CaptureInheritedManagedBootstrapIdentity(lifetime.Outcome)", StringComparison.Ordinal));
        Assert.True(
            desktopProgram.IndexOf("CaptureInheritedManagedBootstrapIdentity(lifetime.Outcome)", StringComparison.Ordinal) <
            desktopProgram.IndexOf("CreateStableLauncherHandoff(", StringComparison.Ordinal));
        Assert.Contains("bootstrapIdentity", desktopProgram, StringComparison.Ordinal);
        AssertContainsAll(
            composition,
            "lifetimeOutcome == InheritedManagedProcessLifetimeOutcome.Captured",
            "InheritedManagedProcessLifetime.CaptureBootstrapIdentity()",
            "ManagedImmutableBootstrapIdentity? expectedIdentity = null");
        AssertContainsAll(contracts, "launcher/NvtFwCombiner.Launcher.exe", "SupportedProtocolVersion = 1");
    }

    /// <summary>Cleanup uncertainty and ordinary-attempt recovery remain one bounded fail-closed contract.</summary>
    [Fact]
    public void ManagedProcessCleanupAndLifetimeRecoveryStayFailClosed()
    {
        string process = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedApplicationProcess.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs");
        string lifetime = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/InheritedManagedProcessLifetime.cs");
        string appCoordinator = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedActivationCoordinator.cs");
        string launcherCoordinator = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.ActiveAttemptRecovery.cs");
        string schema = ReadText("docs/contracts/launcher-bootstrap-v1.schema.json");

        AssertContainsAll(
            process,
            "AggregateException",
            "WaitForExit(process, _waitTimeout)",
            "new((ManagedProcessStartOutcome)result.Outcome, result.ExitCode)");
        Assert.DoesNotContain("TryObserveConfirmedExit", process, StringComparison.Ordinal);
        AssertContainsAll(
            lifetime,
            "Nvt.Core.Launcher.Transport.InheritedManagedProcessLifetime Lifetime",
            "new(ProtocolNames, JobNamePrefix)",
            "Lifetime.Capture(",
            "statePath, (Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind)kind, managedContextAdvertised",
            "Outcome => (InheritedManagedProcessLifetimeOutcome)capture.Outcome",
            "StatePathEnvironment",
            "KindEnvironment",
            "Nvt.Core.Launcher.Transport.ManagedLifetimeProtocol Protocol");
        string launcherProcess = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs");
        AssertContainsAll(launcherProcess, "Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease",
            "InheritedManagedProcessLifetime.Protocol", "lifetime.TryReleaseAcceptedTree()",
            "lifetime.TerminateTreeAndConfirmEmpty(");
        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "AssignProcessToJobObject", "GetFinalPathNameByHandle");
        string[] hosts = ["Launcher", "Desktop"];
        foreach (string host in hosts)
        {
            Assert.Matches(@"if \(lifetime\.Outcome == InheritedManagedProcessLifetimeOutcome\.InvalidInheritedContext\)\s*\{\s*return 22;",
                ReadText($"src/NvtFwCombiner.{host}/Program.cs"));
        }
        AssertContainsAll(appCoordinator, "ActiveLaunchRecorded", "GetLifetimeStatusAsync");
        AssertContainsAll(launcherCoordinator, "ActiveLaunchRecorded", "GetLifetimeStatusAsync");
        Assert.Contains("activeLaunchRecorded", schema, StringComparison.Ordinal);
    }

    /// <summary>Raw recovery, tree authority, and executable identity stay in their declared owners.</summary>
    [Fact]
    public void LauncherRecoveryAndStableExecutableLeaseRemainOwnedAndOrdered()
    {
        string coordinator = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.cs");
        string activeRecovery = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.ActiveAttemptRecovery.cs");
        string contracts = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedVersionRepository.cs");
        string repository = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.cs");
        string stableCustody = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.Native.cs") +
            ReadText("src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath.Native.cs");
        string appProcess = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedApplicationProcess.cs");
        string launcherProcess = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BootstrapStartupProtocol.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/LauncherBootstrapRuntime.cs");
        string stableLeaseTest = ReadText(
            "tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests.LaunchLease.cs");

        Assert.True(
            coordinator.IndexOf("LoadRawStatesAsync", StringComparison.Ordinal) <
            coordinator.IndexOf("RecoverActiveAttemptsAsync", StringComparison.Ordinal));
        Assert.True(
            coordinator.IndexOf("RecoverActiveAttemptsAsync", StringComparison.Ordinal) <
            coordinator.IndexOf("HasCrossJournalConflict", StringComparison.Ordinal));
        AssertContainsAll(activeRecovery, "ActiveLaunchRecorded", "AppMutationPending");
        AssertContainsAll(
            contracts,
            "IManagedExecutableLaunchLease",
            "AcquireApplicationLaunchLeaseAsync",
            "TryValidateForStart");
        AssertContainsAll(repository, "Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository",
            "_launchRepository.AcquireApplicationLaunchLeaseAsync(", "CoreExperienceTranslation.ToNfc(",
            "_translation.ToCore(admission)");
        string stableHandoff = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs");
        string translation = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceTranslation.cs");
        string inheritedLifetime = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/InheritedManagedProcessLifetime.cs");
        AssertContainsAll(stableHandoff, "CoreHandoff = Nvt.Core.Launcher.Transport.StableLauncherHandoff",
            "ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, 128",
            "ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget",
            "new CoreExperienceDependencies.ExecutableLease(ownedLease)");
        AssertContainsAll(translation, "Nvt.Core.Launcher.Transport.InheritedManagedBootstrapIdentityContext",
            "new(Product, 128)", "new CoreExperienceDependencies.BootstrapLaunch(launch)");
        AssertContainsAll(inheritedLifetime, "BootstrapIdentityContext.CaptureAndClear(",
            "Environment.GetEnvironmentVariable, Environment.SetEnvironmentVariable");
        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "class ManagedProcessLifetimeLease", "class StableManagedExecutableLaunchLease",
            "class InheritedManagedBootstrapIdentityContext", "class ImmutableBootstrapProcessLaunch",
            "class BootstrapStartAuthorization");
        AssertContainsAll(
            stableCustody,
            "allowWriteShare: false",
            "uint share = NativeMethods.ShareRead",
            "share |= NativeMethods.ShareWrite");
        AssertContainsAll(
            stableLeaseTest,
            "AcquireApplicationLaunchLeaseAsync",
            "StartUntilReadyAsync",
            "Assert.Throws<IOException>(() => File.Move(executable, displaced))");
        AssertDoesNotContainAny(appProcess, "SHA256", "HasPortableExecutableHeader");
        AssertDoesNotContainAny(launcherProcess, "HasPortableExecutableHeader");
        string dependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        AssertContainsAll(dependencies, "ExecutableLease(A.IManagedExecutableLaunchLease source)",
            "return source.TryValidateForStart();");
        Assert.Contains("new CoreExperienceDependencies.ExecutableLease(executableLease)", appProcess, StringComparison.Ordinal);
        Assert.Contains("TryValidateForStart", launcherProcess, StringComparison.Ordinal);
    }

    /// <summary>Launcher activation shares the existing exact app-state lease and declares no second writer.</summary>
    [Fact]
    public void LauncherBootstrapDeclaresNoIndependentLeaseAuthority()
    {
        string application = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherBootstrapCoordinator.cs");
        string store = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonLauncherBootstrapStateStore.cs");
        string process = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BootstrapStartupProtocol.cs") +
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/LauncherBootstrapRuntime.cs");

        AssertContainsAll(
            application,
            "_appStateStore.TryAcquireWriteLeaseAsync",
            "LoadConsistentStatesAsync",
            "HasCrossJournalConflict",
            "TrySaveLauncherStateAsync");
        Assert.Equal(1, CountOccurrences(application, "await LoadAppStateAsync("));
        Assert.Equal(1, CountOccurrences(application, "await LoadLauncherStateAsync("));
        Assert.DoesNotContain("SaveCoreAsync", application, StringComparison.Ordinal);
        Assert.DoesNotContain("TryAcquireWriteLease", store, StringComparison.Ordinal);
        Assert.DoesNotContain("Mutex", store, StringComparison.Ordinal);
        AssertContainsAll(process, "LauncherReadyProtocol.TryParse", "readyAdmission");
    }

    /// <summary>Every production version-management graph receives the single JSON launcher fence explicitly.</summary>
    [Fact]
    public void VersionManagementProductionCompositionRequiresOneLauncherFence()
    {
        string experience = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/VersionManagementExperience.cs");
        string fence = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/LauncherMutationFence.cs");
        string composition = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs");

        AssertContainsAll(experience, "ILauncherMutationFence launcherFence", "ArgumentNullException.ThrowIfNull(launcherFence)");
        Assert.DoesNotContain("ILauncherMutationFence?", experience, StringComparison.Ordinal);
        Assert.DoesNotContain("NoLauncherMutationFence", fence, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(composition, "new JsonLauncherMutationFence("));
    }

    /// <summary>The outer release contract pins exactly one version-scoped launcher identity.</summary>
    [Fact]
    public void ReleaseManifestPinsVersionScopedLauncherContract()
    {
        string schema = ReadText("docs/contracts/release-manifest-v1.schema.json");

        AssertContainsAll(
            schema,
            "\"schemaVersion\": { \"enum\": [\"1.1\", \"1.2\", \"1.3\"] }",
            "\"versionManagementProtocolVersion\": { \"const\": 1 }",
            "\"distributionMode\": { \"const\": \"manual-only\" }",
            "\"path\": { \"not\": { \"const\": \"NvtFwCombiner.exe\" } }",
            "\"path\": { \"const\": \"launcher/NvtFwCombiner.Launcher.exe\" }",
            "\"maxContains\": 1");
    }

    /// <summary>Every Launcher/Bootstrap schema projects the one canonical 200 MB ceiling.</summary>
    [Fact]
    public void LauncherAndBootstrapSchemasShareCanonicalExecutableCeiling()
    {
        const long expected = 200_000_000;
        string identity = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedLauncherEntry.cs");
        Assert.Contains(
            "public const long MaximumExecutableBytes = 200_000_000;",
            identity,
            StringComparison.Ordinal);
        Assert.Equal(expected, SchemaMaximum(
            "docs/contracts/managed-setup-payload-admission-v1.schema.json",
            "properties", "bootstrap", "properties", "size", "maximum"));
        Assert.Equal(expected, SchemaMaximum(
            "docs/contracts/installer-release-manifest-v1.schema.json",
            "properties", "embeddedBootstrap", "properties", "size", "maximum"));
        Assert.Equal(expected, SchemaMaximum(
            "docs/contracts/launcher-bootstrap-v1.schema.json",
            "$defs", "identity", "properties", "size", "maximum"));
        Assert.Equal(expected, SchemaMaximum(
            "docs/contracts/release-manifest-v1.schema.json",
            "$defs", "launcher", "properties", "size", "maximum"));
    }

    private static long SchemaMaximum(string path, params string[] segments)
    {
        using JsonDocument schema = JsonDocument.Parse(ReadText(path));
        JsonElement value = schema.RootElement;
        foreach (string segment in segments)
        {
            value = value.GetProperty(segment);
        }
        return value.GetInt64();
    }
}
