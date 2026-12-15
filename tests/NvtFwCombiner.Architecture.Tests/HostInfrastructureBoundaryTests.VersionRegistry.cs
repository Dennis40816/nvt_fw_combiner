namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>Registry transports share one parser while NFC keeps its typed product authority.</summary>
    [Fact]
    public void VersionRegistryKeepsTransportPolicyAndFilesystemInTheirOwningLayers()
    {
        string contract = ReadText(
            "src/NvtFwCombiner.Contracts/VersionManagement/UpdateSourceRegistryDocument.cs");
        string application = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/UpdateSourceRegistry.cs");
        string infrastructure = string.Concat(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemUpdateSourceRegistry.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/HttpUpdateSourceRegistry.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryDocumentParser.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryAdapterFactory.cs"));
        string bootstrap = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs");

        Assert.Contains("UpdateSourceRegistryDocument", contract, StringComparison.Ordinal);
        Assert.DoesNotContain("System.IO", contract, StringComparison.Ordinal);
        Assert.Contains("IUpdateSourceRegistry", application, StringComparison.Ordinal);
        Assert.Contains("UpdateSourceRegistryEntryStatus.Latest", application, StringComparison.Ordinal);
        Assert.Contains("UpdateSourceRegistryEntryStatus.Available", application, StringComparison.Ordinal);
        Assert.DoesNotContain("UpdateSourceRegistryEntryStatus.Deprecated =>", application, StringComparison.Ordinal);
        Assert.Contains("FileSystemUpdateSourceRegistry", infrastructure, StringComparison.Ordinal);
        Assert.Contains("HttpUpdateSourceRegistry", infrastructure, StringComparison.Ordinal);
        Assert.Equal(
            2,
            CountOccurrences(infrastructure, "UpdateSourceRegistryDocumentParser.Parse(bytes)"));
        Assert.DoesNotContain("IManagedVersionRepository", infrastructure, StringComparison.Ordinal);
        Assert.DoesNotContain("IUpdateCatalogSource", infrastructure, StringComparison.Ordinal);
        Assert.DoesNotContain("VersionManagerState", infrastructure, StringComparison.Ordinal);
        Assert.Contains("UpdateSourceRegistryAdapterFactory.Create", bootstrap, StringComparison.Ordinal);
    }

    /// <summary>Filesystem Registry and Catalog adapters consume one path-admission owner.</summary>
    [Fact]
    public void VersionRegistryAndCatalogReuseManagedPathSafety()
    {
        string owner = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPathSafety.cs");
        string[] consumers =
        [
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemUpdateSourceRegistry.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryDocumentParser.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemUpdateCatalogSource.cs"),
        ];

        Assert.Contains("PathComparer => WindowsNoFollowPath.PathComparer", owner, StringComparison.Ordinal);
        Assert.Contains("ManagedPathSafety.PathComparer", consumers[1], StringComparison.Ordinal);
        Assert.Contains("RepositoryPathSafety.HasReparseComponent(", consumers[0], StringComparison.Ordinal);
        Assert.Contains("RepositoryPathSafety.HasReparseComponent(", consumers[2], StringComparison.Ordinal);
        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "class RepositoryPathSafety", "bool TryNormalizeExactAbsolutePath(", "bool HasReparseComponent(");
        foreach (string consumer in consumers)
        {
            AssertContainsAll(consumer, "using Nvt.Core.Launcher.Repository;",
                "RepositoryPathSafety.TryNormalizeExactAbsolutePath(");
            AssertDoesNotContainAny(consumer, "IsDeviceExtendedOrAlternateStream", "private static StringComparer PathComparer");
        }
    }

    /// <summary>Fresh setup promotion and recovery never regress to path-based tree mutation.</summary>
    [Fact]
    public void ManagedSetupUsesHandleCustodyInsteadOfPathMoveOrRecursiveDelete()
    {
        string implementation = string.Concat(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Helpers.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.Native.cs"),
            ReadText("src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath.Native.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsStablePathCustody.Promotion.cs"));

        Assert.DoesNotContain("Directory.Move(", implementation, StringComparison.Ordinal);
        Assert.DoesNotContain("recursive: true", implementation, StringComparison.Ordinal);
        Assert.DoesNotContain("NtCreateFile", implementation, StringComparison.Ordinal);
        Assert.Contains("NtSetInformationFile", implementation, StringComparison.Ordinal);
        Assert.Contains("RevalidateClosedTree", implementation, StringComparison.Ordinal);

        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");
        AssertContainsAll(materializer,
            "Nvt.Core.Launcher.Recovery.FileSystemManagedFirstInstallationRootMaterializer",
            "SetupLayout, CoreExperienceDependencies.CreateSeedStore, new CoreExperienceDependencies.SetupMarkerCodec()",
            "_materializer.MaterializeAsync(", "capture.Source");
        AssertDoesNotContainAny(materializer, "TryAcquireImmutableTree(", "Directory.Move(", "recursive: true");
        Assert.False(File.Exists(Path.Combine(Root.FullName,
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsManagedSetupPathCustody.cs")));

    }

    /// <summary>Setup and ordinary install retain one package semantic owner.</summary>
    [Fact]
    public void ManagedSetupReusesTheSingleManagedPackageVerifier()
    {
        string sourceRoot = Path.Combine(Root.FullName, "src");
        string[] declarations =
        [
            .. Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
                .Where(path => File.ReadAllText(path).Contains(
                    "internal static class ManagedPackageVerifier",
                    StringComparison.Ordinal)),
        ];
        string repository = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.Installation.cs");
        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");

        _ = Assert.Single(declarations);
        Assert.Contains("ManagedPackageVerifier.CreatePlanAsync", repository, StringComparison.Ordinal);
        Assert.Contains("ManagedPackageVerifier.ExtractAsync", repository, StringComparison.Ordinal);
        Assert.Contains("ManagedPackageVerifier.VerifyInstalledAsync", repository, StringComparison.Ordinal);
        Assert.DoesNotContain("ManagedPackageVerifier", materializer, StringComparison.Ordinal);
        AssertContainsAll(materializer, "Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository",
            "new CoreExperienceDependencies.PackagePolicy(), PackageLimits",
            "new CoreExperienceDependencies.AdmissionCodec(_translation)");
    }

    /// <summary>Recovery diagnosis has one codec, one typed decision owner, and no second writer.</summary>
    [Fact]
    public void ManagedSetupRecoveryDiagnosisKeepsObservationAndDecisionInOwningLayers()
    {
        string application = string.Concat(
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryDiagnosis.cs"),
            ReadText(
                "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryExecution.cs"));
        string stateStore = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs");
        string codec = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedSetupTransactionCodec.cs");
        string probe = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryProbe.cs");
        string lifetimeProbe = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedProcessLifetimeProbe.cs");
        string lifetimeLease = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedProcessLifetimeLease.cs");
        int statusObserverStart = lifetimeLease.IndexOf(
            "internal static ManagedProcessLifetimeStatus GetStatus(string statePath, string suffix)",
            StringComparison.Ordinal);
        int statusObserverEnd = lifetimeLease.IndexOf(
            "internal bool TerminateTreeAndConfirmEmpty",
            statusObserverStart,
            StringComparison.Ordinal);
        int leaseObserverStart = lifetimeLease.IndexOf(
            "private static ManagedProcessLifetimeStatus GetLeaseStatus",
            StringComparison.Ordinal);
        int leaseObserverEnd = lifetimeLease.IndexOf(
            "private static ManagedProcessLifetimeStatus GetTreeStatus",
            leaseObserverStart,
            StringComparison.Ordinal);
        int treeObserverStart = leaseObserverEnd;
        int treeObserverEnd = lifetimeLease.IndexOf(
            "private static SafeFileHandle? OpenOrCreateJob",
            treeObserverStart,
            StringComparison.Ordinal);
        int openJobStart = lifetimeLease.IndexOf(
            "private static SafeFileHandle? OpenJob(string jobName, uint access)",
            StringComparison.Ordinal);
        int openJobEnd = lifetimeLease.IndexOf(
            "private static string GetJobName",
            openJobStart,
            StringComparison.Ordinal);
        Assert.True(statusObserverStart >= 0 && statusObserverEnd > statusObserverStart);
        Assert.True(leaseObserverStart >= 0 && leaseObserverEnd > leaseObserverStart);
        Assert.True(treeObserverStart >= 0 && treeObserverEnd > treeObserverStart);
        Assert.True(openJobStart >= 0 && openJobEnd > openJobStart);
        string observerChain = string.Concat(
            lifetimeLease[statusObserverStart..statusObserverEnd],
            lifetimeLease[leaseObserverStart..leaseObserverEnd],
            lifetimeLease[treeObserverStart..treeObserverEnd],
            lifetimeLease[openJobStart..openJobEnd]);
        string materializer = string.Concat(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Helpers.cs"));
        string infrastructureRoot = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.VersionManagement.Infrastructure");
        string[] parserOwners =
        [
            .. Directory.EnumerateFiles(infrastructureRoot, "*.cs", SearchOption.AllDirectories)
                .Where(path => File.ReadAllText(path).Contains(
                    "JsonContext.ManagedSetupTransactionDocument",
                    StringComparison.Ordinal)),
        ];

        _ = Assert.Single(parserOwners);
        Assert.EndsWith("ManagedSetupTransactionCodec.cs", parserOwners[0], StringComparison.Ordinal);
        Assert.Contains("ManagedInstallationRecoveryExperience", application, StringComparison.Ordinal);
        Assert.Contains("IManagedSetupRecoveryStateReader", application, StringComparison.Ordinal);
        Assert.Contains("IManagedSetupRecoveryStateStore", stateStore, StringComparison.Ordinal);
        Assert.Contains("StatePathIdentity => _path", stateStore, StringComparison.Ordinal);
        Assert.Contains(
            "DiagnoseAsync(\n        string managedRoot,\n        CancellationToken cancellationToken)",
            application,
            StringComparison.Ordinal);
        Assert.Contains("IManagedProcessLifetimeProbe", application, StringComparison.Ordinal);
        Assert.Contains("ManagedProcessLifetimeKind.Bootstrap", application, StringComparison.Ordinal);
        Assert.Contains("ManagedProcessLifetimeKind.Application", application, StringComparison.Ordinal);
        Assert.Contains("ManagedProcessLifetimeKind.Launcher", application, StringComparison.Ordinal);
        Assert.DoesNotContain("System.IO", application, StringComparison.Ordinal);
        Assert.DoesNotContain("File.", application, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.", application, StringComparison.Ordinal);
        Assert.DoesNotContain("IImmutableBootstrapHandoff", application, StringComparison.Ordinal);
        Assert.DoesNotContain("StartAsync(", application, StringComparison.Ordinal);
        Assert.DoesNotContain("StartUntilReadyAsync", application, StringComparison.Ordinal);
        AssertContainsAll(probe, "Nvt.Core.Launcher.Recovery.FileSystemManagedSetupRecoveryProbe",
            "new CoreExperienceDependencies.SetupMarkerCodec()", "_probe.ObserveAsync(");
        string coreDependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        AssertContainsAll(coreDependencies, "Recovery.IManagedSetupMarkerCodec",
            "ManagedSetupTransactionCodec.Serialize", "ManagedSetupTransactionCodec.Parse");
        Assert.DoesNotContain("File.GetAttributes", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Exists", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Create", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Move", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Write", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Delete", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Create", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Move", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Delete", probe, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.", probe, StringComparison.Ordinal);
        AssertContainsAll(lifetimeProbe, "Nvt.Core.Launcher.Recovery.FileSystemManagedProcessLifetimeProbe",
            "InheritedManagedProcessLifetime.ProtocolNames", "ManagedProcessLifetimeLease.JobNamePrefix", "_probe.ObserveAsync(");
        Assert.DoesNotContain("Start", lifetimeProbe, StringComparison.Ordinal);
        Assert.DoesNotContain("TryAcquire", lifetimeProbe, StringComparison.Ordinal);
        Assert.Contains("GetLeaseStatus(statePath, suffix)", observerChain, StringComparison.Ordinal);
        Assert.Contains("GetTreeStatus(GetJobName(statePath, suffix))", observerChain, StringComparison.Ordinal);
        Assert.Contains("WindowsStablePathCustody.TryAcquireFile", observerChain, StringComparison.Ordinal);
        Assert.Contains("OpenJob(jobName, JobObjectQuery)", observerChain, StringComparison.Ordinal);
        Assert.Contains("OpenJobObject(access, inheritHandle: false, jobName)", observerChain,
            StringComparison.Ordinal);
        Assert.Contains("QueryInformationJobObject(", observerChain, StringComparison.Ordinal);
        Assert.Contains("JobObjectBasicAccountingInformation", observerChain,
            StringComparison.Ordinal);
        Assert.DoesNotContain("OpenJob(jobName, JobObjectAssignProcess", observerChain,
            StringComparison.Ordinal);
        Assert.DoesNotContain("JobObjectAssignProcess", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("AssignProcessToJobObject", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("TerminateJobObject", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("SetInformationJobObject", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("TryAcquire(", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("OpenOrCreateJob", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateJobObject", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("FileMode.OpenOrCreate", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Create", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Create", observerChain, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.Start", observerChain, StringComparison.Ordinal);
        Assert.Contains("new CoreExperienceDependencies.SetupMarkerCodec()", materializer, StringComparison.Ordinal);
        Assert.DoesNotContain("ParseMarker", materializer, StringComparison.Ordinal);
        Assert.Contains("MaximumDocumentBytes = 64 * 1024", codec, StringComparison.Ordinal);
    }

    /// <summary>Recovery mutation accepts one live writer but owns no policy or second lease.</summary>
    [Fact]
    public void ManagedSetupRecoveryExecutionRemainsAMechanicsOnlyAdapter()
    {
        string execution = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryExecution.cs");
        string applicationExecution = ReadText(
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryExecution.cs");

        Assert.Contains("IManagedSetupRecoveryEvidenceProbe", execution, StringComparison.Ordinal);
        Assert.Contains("IManagedSetupRecoveryExecutionPort", execution, StringComparison.Ordinal);
        Assert.Contains("writerLease.HoldsStatePath(_statePath)", execution, StringComparison.Ordinal);
        Assert.Contains(
            "ManagedPackageVerifier.TryReadCanonicalManifest",
            execution,
            StringComparison.Ordinal);
        Assert.DoesNotContain("EmbeddedVersionManagementSchema.ParseStrict", execution,
            StringComparison.Ordinal);
        Assert.DoesNotContain("ReleaseManifestSchema.IsValid", execution, StringComparison.Ordinal);
        Assert.DoesNotContain("JsonSerializer.Deserialize", execution, StringComparison.Ordinal);
        Assert.DoesNotContain("TryAcquireWriteLeaseAsync", execution, StringComparison.Ordinal);
        Assert.DoesNotContain("ManagedSetupRecoveryPolicy", execution, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Delete", execution, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.Start", execution, StringComparison.Ordinal);
        Assert.Contains(
            "internal ManagedSetupRecoveryExecutionRequest(",
            applicationExecution,
            StringComparison.Ordinal);
        int productionConstructions = Directory
            .EnumerateFiles(Path.Combine(Root.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Sum(path => File.ReadAllText(path).Split(
                "new ManagedSetupRecoveryExecutionRequest(",
                StringSplitOptions.None).Length - 1);
        Assert.Equal(1, productionConstructions);
    }
}
