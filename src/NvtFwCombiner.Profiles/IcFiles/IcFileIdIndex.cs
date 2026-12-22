// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

// Kinds and ids are opaque to this index. Document binding supplies both.
internal sealed record IdDeclaration(string Kind, string Id, SourceMark Mark);

internal static class IcFileIdIndex
{
    internal static IcFileResult<bool> RequireUnique(IEnumerable<IdDeclaration> declarations)
    {
        HashSet<(string Kind, string Id)> seen = [];
        foreach (IdDeclaration declaration in declarations)
        {
            if (!seen.Add((declaration.Kind, declaration.Id)))
            {
                return new IcFileResult<bool>.Failure(new IcFileError(
                    IcFileErrorCode.DuplicateId, declaration.Mark, declaration.Id, declaration.Kind));
            }
        }

        return new IcFileResult<bool>.Success(true);
    }
}
