// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Binds the typed product capture to the current trusted declaration roots.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>A changed profile/family tree cannot silently redefine the compatibility baseline.</summary>
    [Fact]
    public void ProductDeclarationRootsAreFrozenForThisBaseline()
    {
        (string BundleId, string Sha256)[] expected =
        [
            ("nt51917-ctrlram-replace-alias-candidate", "e285396f1014b1197bde1b528608af47f9e53a5d4cbe54cab66450b034c18942"),
            ("nt51917-nt51927-general-merge-logical-candidate", "649f0c646e612b41e092439c0ed1502d04b9dcee58a62de45902917612a60af6"),
            ("nt51917-nt51927-shared-facts", "c76b575da7b28cbd920712fc2b0279f7872bb109c22fb788ee02ae72c2632f8d"),
            ("nt51919-nt51929-nt51932-ab-merge", "f082c1b93f895aedd8b1614c860c7da4d1e93c5a2a91366b9b4348cc71b1ca39"),
            ("nt51919-nt51929-nt51932-general-merge-logical-candidate", "4f70de328604c8fe56fd407abb66ca87abbb46785c4c68dfdc988e73d0996d2b"),
            ("nt51919-nt51929-nt51932-shared-facts", "8d214b985da301e115553f88702290867ac2698e781c82c7579bab50be5dba50"),
            ("nt51923-ctrlram-replace-candidate", "5db3dc502d4101b0a760405681aa1959156e83dd7d9ee142acd9c26b5fb214be"),
            ("nt51923-nt51926-general-merge-logical-candidate", "d9769ec15efe2f5ed47a8414bae9cdf167769187e4ee108fe0c4653484ea6f64"),
            ("nt51923-nt51926-shared-facts", "e4e99efe60873f07ee230033aea175bb054bab9bab1a7730db6c57b85552b94c"),
            ("nt51923-standard-merge", "26707141ccf58dc3da87e755f41b9851af44914c6a5b14e1dc81f7cd099dbbcd"),
            ("nt51925-ctrlram-replace-candidate", "bf7827f0d3e56aea12ac52d1ed819c9e566ebf81d402ab20771e6d775ba10c13"),
            ("nt51925-standard-merge-candidate", "8906fedd20e05beffc619b392e6d7b665c9d50344c8ef80293c13a8e30db0a31"),
            ("nt51926-ctrlram-replace-candidate", "b23abd0b6d5e6a06c9632e76ee9c772a8c1e56426d71c88799dbca929933feb1"),
            ("nt51927-ctrlram-replace-candidate", "7043afa212975a84665f575fe7d6e8f24a26375257c31f3523527717d77a553f"),
            ("nt51927-standard-merge", "59b51e5357fd7567315c6cc85289e2d5d78783e6ed027c421409c4a7f8cc6584"),
            ("nt51928-ctrlram-replace-candidate", "15dc32b15a69efb8b20b546cc0b61996988a77fa274f9860a567e6f847390889"),
            ("nt51928-general-merge-logical-candidate", "6d733b20ac46fc0affe626ca43a6e06bdea640f3bc179850a9831f9e812e871e"),
            ("nt51928-standard-merge", "0a511dbcfac0cfb6dcfc1a6faf5fe5818b6d0f6b3e267d6531c518c2917e949e"),
            ("nt51929-ctrlram-replace-candidate", "27783ca3eb047c831675a0139a3bc624df20238e168debe46c1ab2a7c93fd4fa"),
            ("nt51929-standard-merge", "b57bb9346535041d93d659f4173d0fdad659fe506e2d2b93fedb46af8e304011"),
            ("nt51932-ctrlram-replace-candidate", "14180a0a769f50615c287e3765ca08e4235e0da2f7e7932a5acbde184719cb47"),
            ("nt51950-ab-merge", "ca9e992249652028db9666e1f02197d5b92a5f9a017854ab41c14a2774e108a1"),
            ("nt51950-ctrlram-replace-candidate", "ceffe78acb1abb454654495b50817f86cb8e6fc257b79b3343951574ae4dabab"),
            ("nt51950-nt51951-general-merge-logical-candidate", "973966b55ab64092166b45dc000d8be60a49d4a93068611cddb835ce5e3496eb"),
            ("nt51950-nt51951-standard-merge", "ecffb254e15097f64f321e806bd9c6e8eeef478b5ae7f5d9ffd5e1eac8897e1f"),
            ("nt51951-ctrlram-replace-candidate", "4c23685a4d2889f3dca49b461f3ca363c750879d1f13b68c375ca57cb9168ba5"),
        ];

        Assert.Equal(expected.OrderBy(static entry => entry.BundleId, StringComparer.Ordinal),
            BuiltInV2BundleRegistry.All.OrderBy(static entry => entry.Key, StringComparer.Ordinal)
                .Select(static entry => (entry.Key, entry.Value.ContentHash)));
    }
}

