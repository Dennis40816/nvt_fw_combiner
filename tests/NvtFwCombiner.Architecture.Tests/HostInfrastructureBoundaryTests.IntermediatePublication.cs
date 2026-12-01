// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Intermediate exception translation has one filesystem publication owner.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>Forbidden factory and constructor symbols cannot restore a competing translation owner.</summary>
    [Fact]
    public void IntermediateRefusalTranslationHasOnePublicationOwner()
    {
        const string factorySignature = "static CompositionPreRunRefusalException CreateIntermediateRefusal(";
        string owner = ReadText("src/NvtFwCombiner.Infrastructure/Files/AtomicFileCompositionOutputWriter.Intermediate.cs");
        string delegates = string.Join("\n",
            ReadText("src/NvtFwCombiner.Infrastructure/Files/ProtectedCompositionDestinationProvider.Intermediate.cs"),
            ReadText("src/NvtFwCombiner.Infrastructure/Files/AtomicBundleCompositionOutputWriter.Intermediate.cs"));
        string publication = ReadText("src/NvtFwCombiner.Application/Composition/CompositionIntermediatePublication.cs");
        int ownerCount = CountOccurrences(owner, factorySignature);
        int competingCount = CountOccurrences(delegates, factorySignature) +
            CountOccurrences(delegates, "new CompositionPreRunRefusalException") +
            CountOccurrences(publication, factorySignature) +
            CountOccurrences(publication, "static CompositionPreRunRefusalException CreateRefusal(");

        Assert.True(HasSingleIntermediateRefusalOwner(ownerCount, competingCount),
            $"Expected one publication owner; found {ownerCount} owner and {competingCount} competing declarations.");
        Assert.False(HasSingleIntermediateRefusalOwner(ownerCount, competingCount + 1));
    }

    private static bool HasSingleIntermediateRefusalOwner(int ownerCount, int competingCount)
    {
        return ownerCount == 1 && competingCount == 0;
    }
}
