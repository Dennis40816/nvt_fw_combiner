// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks the one boundary that turns internal binding failures into a caller's refusal.</summary>
public sealed class IcDocumentBindTests
{
    /// <summary>A binding failure reaches the caller's refusal with its original error.</summary>
    [Fact]
    public void BindingFailureKeepsItsLocatedError()
    {
        IcFileError? refused = IcDocument.Bind<IcFileError?>(static () =>
        {
            _ = IcRuleSelector.ParseInteger(IcFactValue.String("not-a-count"));
            return null;
        }, static error => error);

        Assert.Equal(new IcFileError(IcFileErrorCode.InvalidField, new SourceMark(1, 1), "not-a-count"), refused);
        Assert.Equal(3, IcDocument.Bind(static () => IcRuleSelector.ParseInteger(IcFactValue.Integer(3)), static _ => 0));
    }

    /// <summary>A raised refusal carries the error it was given.</summary>
    [Fact]
    public void RaisedRefusalReachesTheEntry()
    {
        IcFileError expected = new(IcFileErrorCode.MissingFact, new SourceMark(2, 3), "synthetic");

        Assert.Same(expected, IcDocument.Bind(() => IcDocument.Refuse<IcFileError>(expected), static error => error));
    }

    /// <summary>A failure that is not a binding failure is never reported as one.</summary>
    [Fact]
    public void OtherFailuresPassThrough()
    {
        _ = Assert.Throws<InvalidOperationException>(() =>
            IcDocument.Bind<long>(static () => throw new InvalidOperationException("synthetic invariant failure"), static _ => 0));
    }
}
