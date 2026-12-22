// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents another durable JSON byte writer in the version-manager infrastructure.</summary>
public sealed class DurableJsonStateWriterBoundaryTests
{
    /// <summary>Only the shared writer may own a write-through temporary file and rename sequence.</summary>
    [Fact]
    public void DurableJsonStateWritingHasOneOwner()
    {
        const string directory = "src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/";
        (string Store, string FileType, string Write)[] stores =
        [
            ("JsonVersionManagerStateStore.cs", "P.VersionManagerStateFile", "await _file.WriteAsync(bytes, cancellationToken)"),
            ("JsonLauncherBootstrapStateStore.cs", "P.LauncherBootstrapStateFile", "await _file.TryWriteAsync(bytes, cancellationToken)"),
        ];
        foreach ((string store, string fileType, string write) in stores)
        {
            string source = ReadText(directory + store);
            AssertContainsAll(
                source, "using P = Nvt.Core.Launcher.Persistence;", fileType, write, "await _file.ReadAsync(cancellationToken)");
            AssertDoesNotContainAny(
                source,
                "AtomicOutput", "FileOptions.WriteThrough", "File.Write", "FileStream(", "ReadBoundedFileAsync");
        }

        AssertDoesNotContainAny(ReadProductionSources("NvtFwCombiner.VersionManagement.Infrastructure"),
            "class AtomicOutput", "class DurableJsonStateFileWriter", "File.Move(");
    }
}
