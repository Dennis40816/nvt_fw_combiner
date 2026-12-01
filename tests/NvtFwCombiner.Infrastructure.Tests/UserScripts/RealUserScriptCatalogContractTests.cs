// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.UiPorts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Runs every shared assertion against the real catalog, including unresolved contract conflicts.</summary>
public sealed class RealUserScriptCatalogContractTests : UserScriptCatalogContractTests
{
    /// <summary>Supplies actual files and the existing adapter's injected dependencies.</summary>
    protected override IUserScriptCatalogContractFixture Fixture { get; } = new RealScriptCatalogContractFixture();
}
