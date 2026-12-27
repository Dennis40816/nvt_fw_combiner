// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Interpreter discovery admits only the resolver's candidates and cannot expose executable paths as metadata.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>An unavailable interpreter does not become a selectable application identity.</summary>
    [Fact]
    public async Task MissingInterpretersProduceNoKnownSelections()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSeams seams = new(TimeProvider.System, NoRulesAsync, NoInterpreterVersionAsync);
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams, new UserScriptInterpreterResolver(false, NoExecutable));
        UserScriptCatalogSnapshot before = await ScriptCatalogFixture.ReadAsync(catalog);

        UserScriptCatalogResult result = await catalog.SaveGlobalsAsync(
            new([new(script, null, new UserScriptInterpreterId("python-main"))], before.Revision), TestContext.Current.CancellationToken);

        Assert.Empty(before.Interpreters);
        Assert.Equal(UserScriptStoreFailure.InterpreterNotFound, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        AssertUnchanged(before, await ScriptCatalogFixture.ReadAsync(catalog));
    }

    /// <summary>Missing, malformed and path-shaped version observations refuse the complete catalog.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("/untrusted/interpreter")]
    public async Task UnverifiedInterpreterVersionRefusesCatalog(string? version)
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace,
            new(fixture.Workspace.PathFor("python3"), fixture.Workspace.PathFor("pwsh")));
        UserScriptCatalogSeams seams = new(TimeProvider.System, NoRulesAsync, (interpreter, cancellationToken) =>
        {
            ArgumentNullException.ThrowIfNull(interpreter);
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(version);
        });
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, fixture.Workspace.PathFor));

        UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.Equal(fixture.Workspace.PathFor("user"), Assert.IsType<UserScriptCatalogResult.Refused>(result).Subject);
    }

    /// <summary>A failed usage reader cannot silently admit a version as unused.</summary>
    [Fact]
    public async Task FailedUsageReadNeverAllowsRemoval()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSeams seams = new(TimeProvider.System, UnavailableRulesAsync, NoInterpreterVersionAsync);
        UserScriptCatalog catalog = new(fixture.Workspace.PathFor("user"), seams, new UserScriptInterpreterResolver(false, NoExecutable));

        UserScriptCatalogResult result = await catalog.RemoveAsync(script, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.Equal(fixture.Workspace.PathFor("user"), Assert.IsType<UserScriptCatalogResult.Refused>(result).Subject);
        Assert.Null((await fixture.Catalog.ReadAsync(script, TestContext.Current.CancellationToken)).Failure);
    }

    private static ValueTask<ImmutableArray<UserScriptRule>> UnavailableRulesAsync(UserScriptIdentity script, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        cancellationToken.ThrowIfCancellationRequested();
        throw new IOException("Injected rule-reader failure.");
    }
}
