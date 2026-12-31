// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete products with only the actual IC receipt identities substituted.</summary>
public sealed class IcMetadataEnvelopeProductTests
{

    internal static string FormatFamilyHash(IcRuleCatalog catalog)
    {
        string document = Assert.Single(catalog.Ics.Values.SelectMany(static ic => ic.MetadataFamilies),
            static family => family.ConfigurationProvider).DocumentJson;
        return CanonicalSha256.Compute(Encoding.UTF8.GetBytes(document));
    }
}
