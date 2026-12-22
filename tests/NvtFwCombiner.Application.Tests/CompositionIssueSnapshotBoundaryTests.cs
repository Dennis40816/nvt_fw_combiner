// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Reflection;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Architecture checks over compiled snapshot metadata, without adding a Presentation test dependency.</summary>
[Trait("Category", "Architecture")]
public sealed class CompositionIssueSnapshotBoundaryTests
{
    /// <summary>The Application status exposes the TP SVN transport only through a get-only read-only collection.</summary>
    [Fact]
    public void TpSvnStatusContractHasNoCollectionSetter()
    {
        PropertyInfo property = typeof(AuthoringInputSlotStatus).GetProperty(nameof(AuthoringInputSlotStatus.TpSvnObservations))!;

        Assert.Equal(typeof(IReadOnlyList<AuthoringTpSvnObservation>), property.PropertyType);
        Assert.True(property.CanRead);
        Assert.False(property.CanWrite);
        Assert.Same(typeof(CompositionIssueSnapshotProjector).Assembly, property.DeclaringType!.Assembly);
    }

    /// <summary>The complete contract and projector assembly cannot reference Presentation.</summary>
    [Fact]
    public void SnapshotTypesHaveNoPresentationDependency()
    {
        Assembly application = typeof(CompositionIssueSnapshot).Assembly;
        Type[] contractTypes = [.. application.GetExportedTypes().Where(static type =>
            type.Namespace == "NvtFwCombiner.Application.Composition" &&
            type.Name.StartsWith("CompositionIssue", StringComparison.Ordinal))];

        Assert.NotEmpty(contractTypes);
        Assert.Empty(PresentationDependencies(application.GetReferencedAssemblies()));
        Assert.All(contractTypes, type => Assert.Same(application, type.Assembly));
        Assert.Same(application, typeof(CompositionIssueSnapshotProjector).Assembly);
    }

    /// <summary>The same detector rejects a synthetic forbidden assembly reference.</summary>
    [Fact]
    public void PresentationDependencyDetectorRejectsForbiddenReference()
    {
        AssemblyName[] dependencies = [new("System.Runtime"), new("NvtFwCombiner.Presentation.Avalonia")];

        Assert.Equal("NvtFwCombiner.Presentation.Avalonia", Assert.Single(PresentationDependencies(dependencies)).Name);
    }

    private static AssemblyName[] PresentationDependencies(AssemblyName[] dependencies)
    {
        return [.. dependencies.Where(static dependency =>
            dependency.Name?.StartsWith("NvtFwCombiner.Presentation", StringComparison.Ordinal) == true)];
    }
}
