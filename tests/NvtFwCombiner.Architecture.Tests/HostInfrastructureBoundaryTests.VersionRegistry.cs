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
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/VersionManagementCoreLimits.cs");
        string infrastructure = string.Concat(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryDocumentParser.cs"),
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryAdapterFactory.cs"));
        string bootstrap = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs");

        Assert.Contains("UpdateSourceRegistryDocument", contract, StringComparison.Ordinal);
        Assert.DoesNotContain("System.IO", contract, StringComparison.Ordinal);
        AssertContainsAll(application, "ProductionRegistryId = \"nvt-fw-combiner-production\"", "MaximumRegistryEntries = 16");
        AssertContainsAll(infrastructure, "UpdateSourceRegistrySnapshot.Create(", "VersionManagementCoreLimits.Value,",
            "CoreExperienceTranslation.Product,", "UpdateSourceRegistrySchema.IsValid(", "UpdateSourceRegistryEntry.Create(",
            "UpdateCatalogPublicationAssertion.Create(", "VersionManagementJsonContext.Read.UpdateSourceRegistryDocument",
            "UpdateSources.HttpsRegistry(locator, MaximumRegistryBytes, Decode)",
            "UpdateSources.FileRegistry(locator, MaximumRegistryBytes, Decode)");
        AssertDoesNotContainAny(ReadProductionSources(), "class UpdateSourceRegistrySnapshot", "interface IUpdateSourceRegistry",
            "enum UpdateSourceRegistryEntryStatus", "class VersionEnvironmentSelfTestResult", "record VersionEnvironmentSelfTestAttempt",
            "interface IVersionManagementExperience", "class VersionManagementExperience", "record VersionManagementSnapshot",
            "class ManagedApplicationStartupCoordinator", "interface IManagedApplicationStartupCoordinator",
            "class FileSystemUpdateSourceRegistry", "class HttpUpdateSourceRegistry",
            "class JsonLauncherMutationFence", "class StrictJsonDocumentReader", "JsonDocument ParseStrict(");
        Assert.Equal(2, CountOccurrences(infrastructure, "MaximumRegistryBytes, Decode)"));
        Assert.DoesNotContain("IManagedVersionRepository", infrastructure, StringComparison.Ordinal);
        Assert.DoesNotContain("IUpdateCatalogSource", infrastructure, StringComparison.Ordinal);
        Assert.DoesNotContain("VersionManagerState", infrastructure, StringComparison.Ordinal);
        AssertContainsAll(bootstrap, "updateSourceRegistryPaths.Select(UpdateSourceRegistryAdapterFactory.Create)",
            "new ReplicatedUpdateSourceRegistry(registries)");
    }

    /// <summary>Core owns path admission while NFC selects the catalog and validates its product schema.</summary>
    [Fact]
    public void VersionRegistryAndCatalogReuseManagedPathSafety()
    {
        string owner = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedPathSafety.cs");
        string catalog = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemUpdateCatalogSource.cs");
        string registry = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryDocumentParser.cs");
        string factory = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/UpdateSourceRegistryAdapterFactory.cs");

        Assert.Contains("PathComparer => WindowsNoFollowPath.PathComparer", owner, StringComparison.Ordinal);
        AssertContainsAll(catalog, "UpdateSources.Catalog(", "CatalogV2FileName, MaximumCatalogBytes",
            "CatalogFileName, MaximumCatalogBytes", "V2.LoadAsync(", "v2.Issue == UpdateCatalogLoadIssue.SourceMissing",
            "V1.LoadAsync(", "Exact.LoadCatalogAsync(", "UpdateCatalogSchema.IsValid(", "UpdateCatalogV2Schema.IsValid(",
            "UpdateCatalogValidator.Validate(", "new(version, digest)");
        AssertContainsAll(registry, "UpdateSourceRegistryEntry.Create(", "UpdateSourceRegistrySnapshot.Create(");
        AssertContainsAll(factory, "UpdateSources.FileRegistry(", "UpdateSources.HttpsRegistry(");
        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "class RepositoryPathSafety", "bool TryNormalizeExactAbsolutePath(", "bool HasReparseComponent(");
        AssertDoesNotContainAny(string.Concat(catalog, registry, factory),
            "IsDeviceExtendedOrAlternateStream", "private static StringComparer PathComparer",
            "RepositoryPathSafety.", "ManagedPathSafety.PathComparer", "Path.GetFullPath(", "FileStream",
            "HttpClient", "SHA256.HashData(", "ClassifyReadFailure(");
    }

    /// <summary>Fresh setup promotion and recovery never regress to path-based tree mutation.</summary>
    [Fact]
    public void ManagedSetupUsesHandleCustodyInsteadOfPathMoveOrRecursiveDelete()
    {
        string implementation = string.Concat(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs"),
            ReadText("src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath.Native.cs"));

        Assert.DoesNotContain("Directory.Move(", implementation, StringComparison.Ordinal);
        Assert.DoesNotContain("recursive: true", implementation, StringComparison.Ordinal);
        Assert.DoesNotContain("NtCreateFile", implementation, StringComparison.Ordinal);
        Assert.Contains("NtSetInformationFile", implementation, StringComparison.Ordinal);

        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");
        AssertContainsAll(materializer,
            "Nvt.Core.Launcher.Recovery.FileSystemManagedFirstInstallationRootMaterializer",
            "SetupLayout, CoreExperienceDependencies.CreateSeedStore, new CoreExperienceDependencies.SetupMarkerCodec()",
            "_materializer.MaterializeAsync(", "payload, candidate, seed, progress, cancellationToken)");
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
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.cs");
        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");

        _ = Assert.Single(declarations);
        AssertContainsAll(repository, "_core.VerifyPackageAsync(", "_core.InstallAsync(", "_core.InventoryAsync(");
        AssertDoesNotContainAny(repository, "ManagedPackageVerifier", "ZipArchive");
        Assert.DoesNotContain("ManagedPackageVerifier", materializer, StringComparison.Ordinal);
        string dependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        AssertContainsAll(materializer, "CoreExperienceDependencies.CreateVersionRepository(PackageLimits)");
        AssertContainsAll(dependencies, "R.FileSystemManagedVersionRepository CreateVersionRepository(",
            "new(Product, new PackagePolicy(), limits, new AdmissionCodec())");
    }

    /// <summary>Recovery diagnosis has one codec, one typed decision owner, and no second writer.</summary>
    [Fact]
    public void ManagedSetupRecoveryDiagnosisKeepsObservationAndDecisionInOwningLayers()
    {
        string composition = ReadText("src/NvtFwCombiner.Bootstrap/ManagedDistributionLauncherHostServices.cs");
        string stateStore = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs");
        string codec = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedSetupTransactionCodec.cs");
        string probe = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryProbe.cs");
        string lifetimeProbe = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedProcessLifetimeProbe.cs");
        string materializer = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs");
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
        Assert.Contains("ManagedInstallationRecoveryExperience", composition, StringComparison.Ordinal);
        Assert.Contains("Recovery.IManagedSetupRecoveryStateReader", stateStore, StringComparison.Ordinal);
        Assert.Contains("string StatePathIdentity { get; }", stateStore, StringComparison.Ordinal);
        Assert.Contains("IManagedProcessLifetimeProbe", lifetimeProbe, StringComparison.Ordinal);
        AssertContainsAll(composition, "using Recovery = Nvt.Core.Launcher.Recovery;",
            "Recovery.ManagedInstallationRecoveryExperience recoveryExperience = new(",
            "stateStore, rootProbe, markerProbe, lifetimeProbe, recoveryAdapter");
        Assert.False(File.Exists(Path.Combine(Root.FullName,
            "src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedSetupRecoveryDiagnosis.cs")));
        AssertDoesNotContainAny(ReadProductionSources(), "class ManagedLauncherEntryCoordinator",
            "interface IManagedProcessLifetimeProbe", "interface IManagedSetupRecoveryStateReader",
            "class ImmutableBootstrapExitCodeCodec", "enum ManagedProcessLifetimeKind");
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
            "InheritedManagedProcessLifetime.ProtocolNames", "InheritedManagedProcessLifetime.JobNamePrefix", "_probe.ObserveAsync(");
        Assert.DoesNotContain("Start", lifetimeProbe, StringComparison.Ordinal);
        Assert.DoesNotContain("TryAcquire", lifetimeProbe, StringComparison.Ordinal);
        AssertDoesNotContainAny(lifetimeProbe, "FileMode.OpenOrCreate", "Directory.Create", "CreateJobObject",
            "SetInformationJobObject", "TerminateJobObject", "AssignProcessToJobObject");
        Assert.Contains("new CoreExperienceDependencies.SetupMarkerCodec()", materializer, StringComparison.Ordinal);
        Assert.DoesNotContain("ParseMarker", materializer, StringComparison.Ordinal);
        Assert.Contains("MaximumDocumentBytes = 64 * 1024", codec, StringComparison.Ordinal);
    }

    /// <summary>Recovery mutation accepts one live writer but owns no policy or second lease.</summary>
    [Fact]
    public void ManagedSetupRecoveryExecutionRemainsAMechanicsOnlyAdapter()
    {
        string dependencies = ReadText(
            "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs");
        string composition = ReadText("src/NvtFwCombiner.Bootstrap/ManagedDistributionLauncherHostServices.cs");

        AssertContainsAll(dependencies, "Recovery.FileSystemManagedSetupRecoveryExecution CreateRecoveryExecution",
            "SetupLayout, CreateSeedStore, new PackagePolicy(),", "PackageLimits, new AdmissionCodec()",
            "Recovery.IManagedSetupRecoveryStateStore");
        AssertContainsAll(
            ReadText("src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/JsonVersionManagerStateStore.cs"),
            "P.FileSystemVersionManagerWriteLease.TryAcquireAsync(");
        AssertContainsAll(composition, "CoreExperienceDependencies.CreateRecoveryExecution(exactStatePath)",
            "Recovery.ManagedSetupRecoveryExecutionCoordinator recoveryExecution = new(",
            "stateStore, rootProbe, markerProbe, lifetimeProbe, recoveryAdapter, recoveryAdapter");
        AssertDoesNotContainAny(ReadProductionSources(), "class FileSystemManagedSetupRecoveryExecution",
            "class ManagedInstallationRecoveryExperience", "class ManagedSetupRecoveryExecutionCoordinator",
            "class ManagedSetupRecoveryPolicy", "new ManagedSetupRecoveryExecutionRequest(");
    }
}
