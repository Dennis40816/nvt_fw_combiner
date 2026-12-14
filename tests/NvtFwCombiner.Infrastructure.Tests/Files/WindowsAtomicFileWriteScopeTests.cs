using System.ComponentModel;
using System.Security.AccessControl;
using System.Security.Principal;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Windows anchor failures retain NTSTATUS and distinguish redirected paths.</summary>
public sealed class WindowsAtomicFileWriteScopeTests
{
    /// <summary>Only STATUS_REPARSE_POINT_ENCOUNTERED maps to the stable redirect HRESULT.</summary>
    [Theory]
    [InlineData(unchecked((int)0xC000050B), unchecked((int)0x8007112B))]
    [InlineData(unchecked((int)0xC0000022), unchecked((int)0x80131620))]
    public void AnchorStatusPreservesDiagnosticAndClassifiesOnlyReparse(int status, int expectedHResult)
    {
        IOException failure = WindowsAtomicFileWriteScope.AnchorFailureForStatus(status);

        Assert.Equal(expectedHResult, failure.HResult);
        Assert.Contains($"NTSTATUS 0x{status:X8}", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Saved Rule", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Native Windows anchor errors retain their stable legacy HRESULT and typed filesystem cause.</summary>
    [Theory]
    [InlineData(unchecked((int)0xC0000022), 5)]
    [InlineData(unchecked((int)0xC000007F), 112)]
    [InlineData(unchecked((int)0xC0000106), 206)]
    public void WindowsAnchorCarriesNativeCauseWithoutChangingLegacyHResult(int status, int expectedNative)
    {
        IOException failure = WindowsAtomicFileWriteScope.AnchorFailureForStatus(status);

        Assert.Equal(unchecked((int)0x80131620), failure.HResult);
        Assert.Equal(expectedNative, Assert.IsType<Win32Exception>(failure.InnerException).NativeErrorCode);
    }

    /// <summary>The Windows scope anchors nested target directories until promotion completes.</summary>
    [Fact]
    public void WindowsWriteScopePinsNestedTargetDirectoryUntilDisposed()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var workspace = TempWorkspace.Create("nfc-write-scope-directory-lease");
        string root = workspace.PathFor("authoring");
        string intermediateDirectory = Path.Combine(root, "nested");
        string nestedDirectory = Path.Combine(intermediateDirectory, "rules");
        _ = Directory.CreateDirectory(nestedDirectory);
        string movedRoot = workspace.PathFor("authoring-moved");
        string movedIntermediate = Path.Combine(root, "nested-moved");
        string movedDirectory = Path.Combine(root, "nested", "rules-moved");
        string targetPath = Path.Combine(nestedDirectory, "rule.json");

        using (AtomicFileWriteScope.Open(targetPath))
        {
            _ = Assert.Throws<IOException>(() => Directory.Move(root, movedRoot));
            _ = Assert.Throws<IOException>(() => Directory.Move(intermediateDirectory, movedIntermediate));
            _ = Assert.Throws<IOException>(() => Directory.Move(nestedDirectory, movedDirectory));
            string anchorPath = Assert.Single(
                Directory.EnumerateFiles(nestedDirectory),
                path => Path.GetFileName(path).EndsWith(".lease", StringComparison.Ordinal));
            _ = Assert.Throws<IOException>(() => File.Delete(anchorPath));
        }

        Assert.Empty(Directory.EnumerateFiles(nestedDirectory));
        Directory.Move(nestedDirectory, movedDirectory);
        Directory.Move(movedDirectory, nestedDirectory);
    }

    /// <summary>Writing a child file does not require authority to delete its directory.</summary>
    [Fact]
    public async Task WindowsWriteDoesNotRequireDirectoryDeleteAuthority()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var workspace = TempWorkspace.Create("nfc-write-scope-directory-acl");
        string root = workspace.PathFor("authoring");
        _ = Directory.CreateDirectory(root);
        var directory = new DirectoryInfo(root);
        DirectorySecurity security = directory.GetAccessControl(AccessControlSections.Access);
        string originalAccess = security.GetSecurityDescriptorSddlForm(AccessControlSections.Access);
        SecurityIdentifier currentUser = WindowsIdentity.GetCurrent().User ??
            throw new InvalidOperationException("The Windows test user has no SID.");
        security.AddAccessRule(new FileSystemAccessRule(
            currentUser,
            FileSystemRights.Delete,
            InheritanceFlags.None,
            PropagationFlags.None,
            AccessControlType.Deny));
        directory.SetAccessControl(security);
        try
        {
            string targetPath = Path.Combine(root, "rule.json");
            byte[] bytes = [1, 2, 3];

            await new LocalFileStore().WriteAsync(targetPath, bytes, TestContext.Current.CancellationToken);

            Assert.Equal(bytes, await File.ReadAllBytesAsync(targetPath, TestContext.Current.CancellationToken));
        }
        finally
        {
            var restored = new DirectorySecurity();
            restored.SetSecurityDescriptorSddlForm(originalAccess, AccessControlSections.Access);
            directory.SetAccessControl(restored);
        }
    }
}
