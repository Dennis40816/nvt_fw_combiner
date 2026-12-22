// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static ImmutableArray<string>? ReadMetadataMembership(YamlNode layout)
    {
        if (Optional(layout, "metadata-membership") is null)
        {
            return null;
        }

        ImmutableArray<string> members = Strings(layout, "metadata-membership");
        ImmutableDictionary<string, YamlNode> available = Index(Items(layout, "fields"));
        Require(members.All(available.ContainsKey), layout, "metadata-membership");
        return members;
    }
}
