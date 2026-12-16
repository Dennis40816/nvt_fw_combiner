// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the declared B Header with the effective V2 A-plus-delta read contract.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{

    private static YamlNode Renamed(YamlNode node, string from, string to)
    {
        return node switch
        {
            YamlScalar scalar when scalar.Text == from => scalar with { Text = to },
            YamlMapping mapping => mapping with
            {
                Entries = [.. mapping.Entries.Select(entry => entry with { Value = Renamed(entry.Value, from, to) })],
            },
            YamlSequence sequence => sequence with { Items = [.. sequence.Items.Select(item => Renamed(item, from, to))] },
            _ => node,
        };
    }

}
