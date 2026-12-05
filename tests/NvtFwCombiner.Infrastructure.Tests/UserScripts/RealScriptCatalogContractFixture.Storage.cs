// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

internal sealed partial class RealScriptCatalogContractFixture
{
    private void ConfigureStorageFailure(ScriptCatalogFixture fixture, UserScriptStoreFailure? refusal)
    {
        if (refusal is null)
        {
            return;
        }

        if (refusal == UserScriptStoreFailure.UnsafePath)
        {
            // Directories exercise the regular-file guards without requiring link privileges.
            File.Delete(fixture.Workspace.PathFor("user/script-globals.json"));
            _ = Directory.CreateDirectory(fixture.Workspace.PathFor("user/script-globals.json"));
            _ = Directory.CreateDirectory(_sources.PathFor("import.py"));
            return;
        }

        if (refusal == UserScriptStoreFailure.TooLarge)
        {
            _ = fixture.Workspace.Write("user/script-globals.json", new byte[NvtFwCombiner.Infrastructure.UserScripts.UserScriptCatalog.MaximumGlobalsBytes + 1]);
            _ = _sources.Write("import.py", new byte[UserScriptStorageLimits.MaximumSourceBytes + 1]);
            return;
        }

        if (refusal == UserScriptStoreFailure.Unavailable)
        {
            // Both writers reserve a revision before promotion; invalid JSON prevents either commit.
            _ = fixture.Workspace.Write("user/script-revision.json", [0x7B]);
            return;
        }

        throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Use an owner-specific input for this failure.");
    }
}
