// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Tests report-safe input binding identifiers.</summary>
public sealed class InputArtifactBindingTests
{
    /// <summary>A path-syntax binding id retains its rejection type, message and parameter name.</summary>
    [Fact]
    public void BindingIdRejectsPathSyntax()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new InputArtifactBinding("dp-input", "inputs/dp.bin", "dp-artifact"));

        Assert.Equal("value", error.ParamName);
        Assert.Equal(new ArgumentException(
            "Binding id must be report-safe and must not contain path syntax.", "value").Message,
            error.Message);
    }
}
