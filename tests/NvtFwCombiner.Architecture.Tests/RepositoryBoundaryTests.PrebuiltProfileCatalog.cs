namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class RepositoryBoundaryTests
{

    /// <summary>The observation adapter is passive and the shipped protocol precedes ordinary host startup.</summary>
    [Fact]
    public void AdmissionObservationAndProbeCannotSelectOrTriggerUserServices()
    {
        string probe = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.CatalogProbe.cs");
        AssertDoesNotContainAny(probe, "ResolveCurrentUserLocalStateDirectory", "GetToolchain", "GetEventBuffer",
            "HttpClient", "CreateVersion", "PrebuiltProfileCatalogCodec", "File.", "Directory.", "Process.");
        string program = ReadText("src/NvtFwCombiner.Desktop/Program.cs");
        AssertStartupStageOrder(program, "TryHandleRuntimeTrustProbe", "TryHandleProfileCatalogProbe", "ParseManagedHostOptions(args)");

    }

}
