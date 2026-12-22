// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.UiPorts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Runs shared port assertions and owner-specific filesystem failures against the real catalog.</summary>
public sealed partial class RealUserScriptCatalogContractTests : UserScriptCatalogContractTests
{
    /// <summary>Supplies actual files and the existing adapter's injected dependencies.</summary>
    protected override IUserScriptCatalogContractFixture Fixture { get; } = new RealScriptCatalogContractFixture();
}
