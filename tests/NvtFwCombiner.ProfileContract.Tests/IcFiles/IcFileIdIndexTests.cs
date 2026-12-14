// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Verifies ic File Id Index Tests.</summary>
public sealed partial class IcFileIdIndexTests
{
    /// <summary>Verifies the Same Id May Exist In Different Opaque Document Kinds.</summary>
    [Fact]
    public void TheSameIdMayExistInDifferentOpaqueDocumentKinds()
    {
        _ = IcFileAssertions.Success(IcFileIdIndex.RequireUnique(
            [new IdDeclaration("kind-a", "item", new SourceMark(1, 1)),
             new IdDeclaration("kind-b", "item", new SourceMark(2, 1))]));
    }

    /// <summary>Verifies duplicate Id Within One Kind Is Rejected At The Second Declaration.</summary>
    [Fact]
    public void DuplicateIdWithinOneKindIsRejectedAtTheSecondDeclaration()
    {
        IcFileResult<bool> result = IcFileIdIndex.RequireUnique(
            [new IdDeclaration("kind-a", "item", new SourceMark(1, 1)),
             new IdDeclaration("kind-a", "item", new SourceMark(7, 1))]);

        Assert.Equal(new IcFileError(IcFileErrorCode.DuplicateId, new SourceMark(7, 1), "item", "kind-a"),
            IcFileAssertions.Failure(result, IcFileErrorCode.DuplicateId));
    }
}
