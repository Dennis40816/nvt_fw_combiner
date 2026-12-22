// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Provisions sources, dependencies and faults without replacing the catalog under test.</summary>
public interface IUserScriptCatalogContractFixture : IDisposable
{
    /// <summary>Creates an isolated catalog with synthetic library, approval and usage data.</summary>
    IUserScriptCatalog Create(UiPortSample sample, UserScriptStoreFailure? refusal = null);

    /// <summary>Supplies an existing source of the requested language, virtual or filesystem-backed.</summary>
    string ImportSource(string name);
}
