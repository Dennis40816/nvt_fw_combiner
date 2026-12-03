using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class FileSystemManagedVersionRepositoryTests
{
    /// <summary>An existing writer makes immutable capture fail with its stable custody reason.</summary>
    [Fact]
    public async Task InstallReportsExistingCaptureContentionWhileFileIsOpenForWriting()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");

        using var writer = new FileStream(
            Path.Combine(managedRoot, "versions", "0.10.6", "README.txt"),
            FileMode.Open,
            FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);
        ManagedVersionInstallResult conflict = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, conflict.Issue);
        Assert.Equal("existing-capture:Contended", conflict.FailureDetail);
        Assert.Null(conflict.Admission);
        Assert.False(conflict.WasAlreadyInstalled);
    }
}
