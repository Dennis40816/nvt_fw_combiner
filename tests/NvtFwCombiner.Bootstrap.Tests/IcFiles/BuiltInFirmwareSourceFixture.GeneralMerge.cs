// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses each source's real catalog and authoring planner for all draft comparisons.</summary>
public sealed partial class BuiltInFirmwareSourceFixture
{
    private readonly Lazy<BuiltInGeneralAuthoringPlanner> _v2General;
    private readonly Lazy<BuiltInGeneralAuthoringPlanner> _icGeneral;

    /// <summary>Defers catalog loading until a planner comparison requires it.</summary>
    public BuiltInFirmwareSourceFixture()
    {
        _v2General = new(() => CreateGeneralPlanner(V2));
        _icGeneral = new(() => CreateGeneralPlanner(Ic));
    }

    internal BuiltInGeneralAuthoringPlanner V2General => _v2General.Value;
    internal BuiltInGeneralAuthoringPlanner IcGeneral => _icGeneral.Value;

    private static BuiltInGeneralAuthoringPlanner CreateGeneralPlanner(IBuiltInFirmwareSource firmwareSource)
    {
        CanonicalCapabilityCatalog catalog = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
            firmwareSource, loadPolicy: firmwareSource is V2BuiltInFirmwareSource v2
                ? () => CanonicalCapabilityCatalogMigrationTests.RebindV2Policy(
                    CanonicalCapabilityCatalogMigrationTests.LoadV2Policy(), v2)
                : null));
        CanonicalCapabilityCompilerAdapter compiler = new(catalog, firmwareSource.CreateDynamicCompiler().Require());
        return new BuiltInGeneralAuthoringPlanner(firmwareSource, catalog, compiler,
            new CanonicalCapabilityExperience(catalog, catalog));
    }
}
