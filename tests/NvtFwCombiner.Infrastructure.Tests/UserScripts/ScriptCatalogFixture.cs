// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

internal sealed class ScriptCatalogFixture : IDisposable
{
    internal TempWorkspace Workspace { get; } = TempWorkspace.Create("nfc-script-catalog");
    // Tests are the sole writer; the injected reader observes one immutable snapshot.
    internal ImmutableDictionary<UserScriptIdentity, ImmutableArray<UserScriptRule>> Rules { get; set; } = [];

    internal UserScriptCatalog Catalog { get; }

    internal ScriptCatalogFixture()
    {
        Catalog = CreateCatalog();
    }

    internal UserScriptCatalog CreateCatalog(Func<CancellationToken, ValueTask>? beforeReplace = null,
        Func<UserScriptIdentity, CancellationToken, ValueTask<ImmutableArray<UserScriptRule>>>? readRules = null,
        Func<CancellationToken, ValueTask>? beforeInterpreterSettingsReplace = null, TimeProvider? timeProvider = null)
    {
        UserScriptCatalogSeams seams = new(timeProvider ?? TimeProvider.System, readRules ?? ReadRulesAsync, ReadVersionAsync);
        if (beforeReplace is not null)
        {
            seams = seams with { BeforeGlobalsReplace = beforeReplace };
        }
        if (beforeInterpreterSettingsReplace is not null)
        {
            seams = seams with { BeforeInterpreterSettingsReplace = beforeInterpreterSettingsReplace };
        }

        return new(Workspace.PathFor("user"), seams,
            new UserScriptInterpreterResolver(false, Workspace.PathFor));
    }

    internal async Task<UserScriptIdentity> ImportAsync(string name = "script.py", byte marker = 1)
    {
        string source = Workspace.Write("source" + Path.GetExtension(name), [marker]);
        UserScriptLibraryResult imported = await Catalog.ImportAsync(name, source, TestContext.Current.CancellationToken);
        Assert.Null(imported.Failure);
        return Assert.IsType<UserScriptIdentity>(imported.Identity);
    }

    internal async Task<UserScriptCatalogSnapshot> SeedAsync(int count)
    {
        UserScriptUserFolder folder = new(Workspace.PathFor("user"), TimeProvider.System);
        using (FileStream custody = await folder.LockAsync(TestContext.Current.CancellationToken))
        {
            _ = await folder.AdvanceRevisionAsync(TestContext.Current.CancellationToken);
        }

        ImmutableArray<UserScriptGlobalEntry>.Builder entries = ImmutableArray.CreateBuilder<UserScriptGlobalEntry>();
        foreach (int index in Enumerable.Range(0, count))
        {
            string name = "script-" + index.ToString("D4", System.Globalization.CultureInfo.InvariantCulture) + ".py";
            byte[] source = System.Text.Encoding.UTF8.GetBytes(name);
            UserScriptIdentity script = new(name, CanonicalSha256.Compute(source));
            _ = Workspace.Write(Path.Combine("user", "scripts", name, script.Sha256), source);
            entries.Add(new(script));
        }

        UserScriptCatalogSnapshot before = await ReadAsync();
        return Assert.IsType<UserScriptCatalogResult.Ready>(await Catalog.SaveGlobalsAsync(
            new(entries.ToImmutable(), before.Revision), TestContext.Current.CancellationToken)).Snapshot;
    }

    internal Task<UserScriptCatalogSnapshot> ReadAsync()
    {
        return ReadAsync(Catalog);
    }

    internal static async Task<UserScriptCatalogSnapshot> ReadAsync(IUserScriptCatalog catalog)
    {
        return Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
    }

    internal static async Task<byte[]> ReadBytesAsync(string path)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using MemoryStream bytes = new();
        await stream.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        return bytes.ToArray();
    }

    // Synthetic initial state, arranged before the first catalog operation.
    internal static void SeedInterpreterSettings(TempWorkspace workspace, UserScriptInterpreterSettings settings)
    {
        _ = workspace.Write("user/script-revision.json", JsonSerializer.SerializeToUtf8Bytes(
            new UserScriptRevisionDocument
            {
                SchemaVersion = 1,
                Revision = 1,
            }, UserScriptSettingsJson.Default.UserScriptRevisionDocument));
        _ = workspace.Write(Path.Combine("user", UserScriptCatalog.InterpretersFileName), JsonSerializer.SerializeToUtf8Bytes(
            new UserScriptInterpretersDocument
            {
                SchemaVersion = 1,
                PythonPath = settings.PythonPath,
                PowerShellPath = settings.PowerShellPath,
            }, UserScriptSettingsJson.Default.UserScriptInterpretersDocument));
    }

    private ValueTask<ImmutableArray<UserScriptRule>> ReadRulesAsync(UserScriptIdentity script, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Rules.GetValueOrDefault(script, []));
    }

    private static ValueTask<string?> ReadVersionAsync(ResolvedUserScriptInterpreter interpreter, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<string?>(interpreter.Language == UserScriptLanguage.Python ? "Python 3.13" : "7.5");
    }

    public void Dispose()
    {
        Workspace.Dispose();
    }
}
