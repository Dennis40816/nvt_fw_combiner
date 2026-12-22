using Nvt.Core.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Tests bundle-relative path confinement in the shared filesystem guard.</summary>
public sealed class FileSystemPathGuardTests
{
    /// <summary>Resolving the destination preserves a tab in the leaf without writing a file. V0 pins today's result; the owner decides the union in V1.</summary>
    [Fact]
    public void OutputPathResolutionRetainsEmbeddedTab()
    {
        using var workspace = TempWorkspace.Create();

        // V0 pins current behavior; owner decides the union in V1.
        Assert.Equal(workspace.PathFor("output\t1.bin"),
            RootedPathGuard.ResolveFileNameUnderRoot("output\t1.bin", workspace.Root));
    }
}
