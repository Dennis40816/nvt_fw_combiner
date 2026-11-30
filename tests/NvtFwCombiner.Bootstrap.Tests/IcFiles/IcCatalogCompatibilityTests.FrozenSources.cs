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
            ("nt51917-ctrlram-replace-alias-candidate", "8873a5e5fe5c7190afb8c00b24557cf22200e0c3afbb95924e73cad7e4a3f200"),
            ("nt51917-nt51927-general-merge-logical-candidate", "649f0c646e612b41e092439c0ed1502d04b9dcee58a62de45902917612a60af6"),
            ("nt51917-nt51927-shared-facts", "c76b575da7b28cbd920712fc2b0279f7872bb109c22fb788ee02ae72c2632f8d"),
            ("nt51919-nt51929-nt51932-ab-merge", "f082c1b93f895aedd8b1614c860c7da4d1e93c5a2a91366b9b4348cc71b1ca39"),
            ("nt51919-nt51929-nt51932-general-merge-logical-candidate", "4f70de328604c8fe56fd407abb66ca87abbb46785c4c68dfdc988e73d0996d2b"),
            ("nt51919-nt51929-nt51932-shared-facts", "8d214b985da301e115553f88702290867ac2698e781c82c7579bab50be5dba50"),
            ("nt51923-ctrlram-replace-candidate", "86658f7a279fa34a49e49eea329c0e6b8679c575128482ca879a438c6408a5bc"),
            ("nt51923-nt51926-general-merge-logical-candidate", "d9769ec15efe2f5ed47a8414bae9cdf167769187e4ee108fe0c4653484ea6f64"),
            ("nt51923-nt51926-shared-facts", "e4e99efe60873f07ee230033aea175bb054bab9bab1a7730db6c57b85552b94c"),
            ("nt51923-standard-merge", "26707141ccf58dc3da87e755f41b9851af44914c6a5b14e1dc81f7cd099dbbcd"),
            ("nt51925-ctrlram-replace-candidate", "269a2e4f36a5275fd63d1982882f0321719212356963691cd69978ed7a85fd6b"),
            ("nt51925-standard-merge-candidate", "8906fedd20e05beffc619b392e6d7b665c9d50344c8ef80293c13a8e30db0a31"),
            ("nt51926-ctrlram-replace-candidate", "241d2059770c4a88c2ec20e582652832e3ea3d0e51a07711a6827707e53b8cfa"),
            ("nt51927-ctrlram-replace-candidate", "f4fb397c04a86535385f2299d58dc9295ee903ba3c17e289a37bf4ab315ed74c"),
            ("nt51927-standard-merge", "59b51e5357fd7567315c6cc85289e2d5d78783e6ed027c421409c4a7f8cc6584"),
            ("nt51928-ctrlram-replace-candidate", "ead5392a842068602a7ab8b6661fe872cb1e1dd435d89448f799caaa345805fb"),
            ("nt51928-general-merge-logical-candidate", "6d733b20ac46fc0affe626ca43a6e06bdea640f3bc179850a9831f9e812e871e"),
            ("nt51928-standard-merge", "0a511dbcfac0cfb6dcfc1a6faf5fe5818b6d0f6b3e267d6531c518c2917e949e"),
            ("nt51929-ctrlram-replace-candidate", "44aa7eedca9bece677656a1b34b340aec162e961e41d0f3124693fc29b705e0a"),
            ("nt51929-standard-merge", "b57bb9346535041d93d659f4173d0fdad659fe506e2d2b93fedb46af8e304011"),
            ("nt51932-ctrlram-replace-candidate", "4fae4735565c84a311f7586db75c274a77e58c96078779ad15a079cb2c55fe99"),
            ("nt51950-ab-merge", "68b3a4d6daa55ba9ac76dc4b1815f744f0f1ff82afa734b24b7a28afae5e677c"),
            ("nt51950-ctrlram-replace-candidate", "dd838e5d639ba6302b51e76421712a2e1311da52142a4e7e683384020ccd928e"),
            ("nt51950-nt51951-general-merge-logical-candidate", "973966b55ab64092166b45dc000d8be60a49d4a93068611cddb835ce5e3496eb"),
            ("nt51950-nt51951-standard-merge", "ecffb254e15097f64f321e806bd9c6e8eeef478b5ae7f5d9ffd5e1eac8897e1f"),
            ("nt51951-ctrlram-replace-candidate", "6f13c26b5bf5a95d13e0b7004fc95ab5fa90da61c2cceee6b60ba41cdc9df1fa"),
        ];

        Assert.Equal(expected.OrderBy(static entry => entry.BundleId, StringComparer.Ordinal),
            BuiltInV2BundleRegistry.All.OrderBy(static entry => entry.Key, StringComparer.Ordinal)
                .Select(static entry => (entry.Key, entry.Value.ContentHash)));
    }
}

