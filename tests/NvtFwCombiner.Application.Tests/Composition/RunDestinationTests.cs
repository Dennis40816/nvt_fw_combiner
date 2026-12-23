using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Tests.Composition;

/// <summary>Tests the one typed run destination.</summary>
public sealed class RunDestinationTests
{
    /// <summary>An explicit target keeps the selected name; an automatic target keeps only the directory.</summary>
    [Fact]
    public void SelectedPathCreatesExplicitOrAutomaticTarget()
    {
        string directory = Path.GetFullPath("delivery");
        string path = Path.Combine(directory, "image.bin");

        Assert.Equal(new OutputTarget.Explicit(directory, "image.bin"), OutputTarget.FromPath(path));
        Assert.Equal(new OutputTarget.Automatic(directory), OutputTarget.FromPath(path, usesAutomaticName: true));
        _ = Assert.Throws<ArgumentException>(() => OutputTarget.FromPath(directory + Path.DirectorySeparatorChar));
    }

    /// <summary>Only Preview writes nothing.</summary>
    [Fact]
    public void OnlyPreviewIsNotABuild()
    {
        Assert.False(new RunDestination.Preview().IsBuild);
        Assert.True(new RunDestination.Loose(new OutputTarget.Automatic("delivery")).IsBuild);
    }
}
