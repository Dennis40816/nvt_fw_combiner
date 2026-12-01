// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

internal sealed class RealScriptCatalogContractFixture : IUserScriptCatalogContractFixture
{
    private readonly TempWorkspace _sources = TempWorkspace.Create("nfc-script-contract-sources");
    // One test instance is the sole writer; each catalog owns a separate workspace.
    private readonly List<ScriptCatalogFixture> _catalogs = [];

    public IUserScriptCatalog Create(UiPortSample sample, UserScriptStoreFailure? refusal = null)
    {
        ScriptCatalogFixture fixture = new();
        _catalogs.Add(fixture);
        UserScriptIdentity[] scripts = SeedSources(fixture, UiPortSamples.Count(sample));
        SeedSettings(fixture, scripts);
        if (scripts.Length > 0)
        {
            fixture.Rules = fixture.Rules.Add(scripts[0], [new UserScriptRule("user-demo", "rule.yaml")]);
        }

        // Only the usage dependency is faulted. Independent import/approval methods
        // still execute the real owners; blanket fake refusals must remain visible as conflicts.
        return fixture.CreateCatalog(readRules: (script, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return refusal is { } failure
                ? ValueTask.FromException<ImmutableArray<UserScriptRule>>(new UserScriptUserFolder.StoreException(failure))
                : ValueTask.FromResult(fixture.Rules.GetValueOrDefault(script, []));
        });
    }

    public string ImportSource(string name)
    {
        return _sources.Write("import" + Path.GetExtension(name), Source(501));
    }

    private static UserScriptIdentity[] SeedSources(ScriptCatalogFixture fixture, int count)
    {
        List<UserScriptIdentity> scripts = [];
        foreach (int index in Enumerable.Range(0, count))
        {
            byte[] bytes = Source(index);
            UserScriptIdentity script = new("script-" + UiPortSamples.Id(index) + ".py", UserScriptProcessorAdapter.Hash(bytes));
            _ = fixture.Workspace.Write(Path.Combine("user", "scripts", script.Name, script.Sha256), bytes);
            scripts.Add(script);
        }

        return [.. scripts.OrderBy(static script => script.Name, StringComparer.Ordinal)];
    }

    private static void SeedSettings(ScriptCatalogFixture fixture, UserScriptIdentity[] scripts)
    {
        UserScriptGlobalsDocument globals = new()
        {
            SchemaVersion = 1,
            Entries = [.. scripts.Select(static script => new UserScriptGlobalDocument
            {
                Name = script.Name,
                Sha256 = script.Sha256,
                TimeoutSeconds = null,
                InterpreterId = null,
            })],
        };
        UserScriptApprovalDocument approvals = new()
        {
            SchemaVersion = 1,
            ApprovedSha256 = scripts.Length > 1 ? [scripts[1].Sha256] : [],
        };
        _ = fixture.Workspace.Write(Path.Combine("user", UserScriptCatalog.GlobalsFileName),
            JsonSerializer.SerializeToUtf8Bytes(globals, UserScriptSettingsJson.Default.UserScriptGlobalsDocument));
        _ = fixture.Workspace.Write("user/script-approvals.json",
            JsonSerializer.SerializeToUtf8Bytes(approvals, UserScriptApprovalJson.Default.UserScriptApprovalDocument));
    }

    private static byte[] Source(int index)
    {
        return Encoding.UTF8.GetBytes("print(" + UiPortSamples.Id(index) + ")\n");
    }

    public void Dispose()
    {
        foreach (ScriptCatalogFixture fixture in _catalogs)
        {
            fixture.Dispose();
        }

        _sources.Dispose();
    }
}
