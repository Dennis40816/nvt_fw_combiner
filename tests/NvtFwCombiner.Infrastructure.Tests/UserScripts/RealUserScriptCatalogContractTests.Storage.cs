// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Exercises real storage faults only at the owners that can produce them.</summary>
public sealed partial class RealUserScriptCatalogContractTests
{
    /// <summary>Actual non-regular files, oversized files and a corrupt revision refuse every affected operation.</summary>
    [Theory]
    [InlineData(UserScriptStoreFailure.UnsafePath)]
    [InlineData(UserScriptStoreFailure.TooLarge)]
    [InlineData(UserScriptStoreFailure.Unavailable)]
    public async Task StorageFailureCannotGrantApproval(UserScriptStoreFailure failure)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal, failure);

        UserScriptCatalogResult listing = await catalog.ReadCatalogAsync([], CancellationToken.None);
        UserScriptLibraryResult import = await catalog.ImportAsync("imported.py", ImportSource("imported.py"), CancellationToken.None);
        UserScriptApprovalResult approval = await catalog.SetApprovalAsync(UiPortSamples.BaseHash, true, CancellationToken.None);

        UserScriptCatalogResult saved = await catalog.SaveGlobalsAsync(new([], 0), CancellationToken.None);
        UserScriptCatalogResult removed = await catalog.RemoveAsync(new("missing.py", UiPortSamples.BaseHash), CancellationToken.None);

        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(saved).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(removed).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(listing).Failure);
        Assert.Equal(failure, import.Failure);
        Assert.Empty(import.Bytes.ToArray());
        Assert.False(approval.Approved);
        Assert.Equal(failure, approval.Failure);
    }

    /// <summary>Name admission failures originate in the library and cannot change consent or catalog state.</summary>
    [Theory]
    [InlineData("nfc_script.py", UserScriptStoreFailure.InvalidName)]
    [InlineData("Script.py", UserScriptStoreFailure.NameCaseConflict)]
    public async Task LibraryNameFailurePreservesCatalogAndApprovals(string name, UserScriptStoreFailure failure)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        string source = fixture.Workspace.Write("candidate.py", [2]);

        UserScriptLibraryResult import = await fixture.Catalog.ImportAsync(name, source, TestContext.Current.CancellationToken);
        UserScriptLibraryResult read = await fixture.Catalog.ReadAsync(new(name, script.Sha256), TestContext.Current.CancellationToken);

        AssertLibraryRefused(failure, import);
        AssertLibraryRefused(failure, read);
        Assert.Equal(new UserScriptApprovalResult(false),
            await fixture.Catalog.ReadApprovalAsync(script.Sha256, TestContext.Current.CancellationToken));
        AssertCatalogUnchanged(before, await fixture.ReadAsync());
    }

    /// <summary>Absent source and version inputs are library failures while the remaining catalog stays readable.</summary>
    [Fact]
    public async Task MissingSourceAndVersionPreserveCatalogAndApprovals()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptIdentity missing = new("missing.py", UiPortSamples.BaseHash);

        UserScriptLibraryResult import = await fixture.Catalog.ImportAsync(missing.Name,
            fixture.Workspace.PathFor("missing.py"), TestContext.Current.CancellationToken);
        UserScriptLibraryResult read = await fixture.Catalog.ReadAsync(missing, TestContext.Current.CancellationToken);
        UserScriptCatalogResult remove = await fixture.Catalog.RemoveAsync(missing, TestContext.Current.CancellationToken);

        AssertLibraryRefused(UserScriptStoreFailure.NotFound, import);
        AssertLibraryRefused(UserScriptStoreFailure.NotFound, read);
        Assert.Equal(UserScriptStoreFailure.NotFound, Assert.IsType<UserScriptCatalogResult.Refused>(remove).Failure);
        Assert.Equal(new UserScriptApprovalResult(false),
            await fixture.Catalog.ReadApprovalAsync(script.Sha256, TestContext.Current.CancellationToken));
        AssertCatalogUnchanged(before, await fixture.ReadAsync());
    }

    /// <summary>Tampered stored bytes refuse reads, reimport and catalog mutations without granting or overwriting anything.</summary>
    [Fact]
    public async Task HashMismatchRefusesLibraryAndCatalogWithoutChangingApproval()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        byte[] tampered = [9];
        string path = fixture.Workspace.Write(Path.Combine("user", "scripts", script.Name, script.Sha256), tampered);

        UserScriptLibraryResult read = await fixture.Catalog.ReadAsync(script, TestContext.Current.CancellationToken);
        UserScriptLibraryResult import = await fixture.Catalog.ImportAsync(script.Name,
            fixture.Workspace.PathFor("source.py"), TestContext.Current.CancellationToken);

        AssertLibraryRefused(UserScriptStoreFailure.HashMismatch, read);
        AssertLibraryRefused(UserScriptStoreFailure.HashMismatch, import);
        await AssertCatalogStorageRefusedAsync(fixture.Catalog, script, UserScriptStoreFailure.HashMismatch);
        Assert.Equal(new UserScriptApprovalResult(false),
            await fixture.Catalog.ReadApprovalAsync(script.Sha256, TestContext.Current.CancellationToken));
        Assert.Equal(tampered, await ScriptCatalogFixture.ReadBytesAsync(path));
    }

    private static void AssertLibraryRefused(UserScriptStoreFailure expected, UserScriptLibraryResult result)
    {
        Assert.Equal(expected, result.Failure);
        Assert.Null(result.Identity);
        Assert.Empty(result.Bytes.ToArray());
    }

    private static async Task AssertCatalogStorageRefusedAsync(UserScriptCatalog catalog, UserScriptIdentity script,
        UserScriptStoreFailure expected)
    {
        UserScriptCatalogResult read = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult save = await catalog.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);
        UserScriptCatalogResult remove = await catalog.RemoveAsync(script, TestContext.Current.CancellationToken);

        Assert.Equal(expected, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(expected, Assert.IsType<UserScriptCatalogResult.Refused>(save).Failure);
        Assert.Equal(expected, Assert.IsType<UserScriptCatalogResult.Refused>(remove).Failure);
    }
}
