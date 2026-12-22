// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Executes the shared contract against the copyable fake.</summary>
public sealed partial class FakeUserScriptCatalogContractTests : UserScriptCatalogContractTests
{
    /// <summary>Supplies virtual sources and the fake's deterministic refusal injection.</summary>
    protected override IUserScriptCatalogContractFixture Fixture { get; } = new FakeScriptCatalogContractFixture();
}

internal sealed class FakeScriptCatalogContractFixture : IUserScriptCatalogContractFixture
{
    public IUserScriptCatalog Create(UiPortSample sample, UserScriptStoreFailure? refusal = null)
    {
        return new FakeUserScriptCatalog(sample, refusal);
    }

    public string ImportSource(string name)
    {
        return "import" + Path.GetExtension(name);
    }

    public void Dispose()
    {
    }
}
