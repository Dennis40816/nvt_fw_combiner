namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal sealed record ManagedSetupTransactionDocument(
    string SchemaVersion,
    string Product,
    int LauncherSetupProtocolVersion,
    string TransactionId,
    string ManagedRootIdentity,
    string StatePathIdentity,
    ManagedSetupContentIdentityDocument DistributionLauncherExecutable,
    ManagedSetupPayloadAdmissionDocument PayloadAdmission,
    ManagedSetupCandidateDocument Candidate,
    string[] OwnedPaths,
    string Phase);

internal sealed record ManagedSetupContentIdentityDocument(long Size, string Sha256);

internal sealed record ManagedSetupPayloadAdmissionDocument(
    long DescriptorSize,
    string DescriptorSha256,
    string BootstrapInstalledFileName,
    long BootstrapSize,
    string BootstrapSha256);

internal sealed record ManagedSetupCandidateDocument(
    long RegistryRevision,
    string RegistryDigest,
    int CatalogSchemaVersion,
    string CatalogLatestVersion,
    string CatalogDigest,
    string CatalogPath,
    string RegistryId,
    string SourceRoot,
    string SourceStatus,
    string Version,
    string PackagePath,
    long PackageSize,
    string PackageSha256,
    string ReleaseManifestSha256,
    string EntryIdentity);

internal sealed record ManagedSetupPayloadAdmissionDescriptorDocument(
    string SchemaVersion,
    string Product,
    string PayloadKind,
    int LauncherSetupProtocolVersion,
    string LauncherVersion,
    string RuntimeIdentifier,
    string SourceCommit,
    ManagedSetupEmbeddedBootstrapDocument Bootstrap);

internal sealed record ManagedSetupEmbeddedBootstrapDocument(
    string ResourceName,
    string InstalledFileName,
    long Size,
    string Sha256,
    int VersionManagementProtocolVersion,
    string SourceCommit);
