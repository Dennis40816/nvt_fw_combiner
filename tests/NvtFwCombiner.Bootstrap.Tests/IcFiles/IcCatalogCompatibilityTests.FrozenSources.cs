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
            ("nt51917-ctrlram-replace-alias-candidate", "1503be50e4dfe8d793ea19961e65520c667314c2f5544c8b60e950597820c57a"),
            ("nt51917-nt51927-customized-merge-logical-candidate", "1aa750dd8546a3eb87b003bceaa92742eebfd2e7b79d766b0f2d29a729b24c32"),
            ("nt51917-nt51927-shared-facts", "c76b575da7b28cbd920712fc2b0279f7872bb109c22fb788ee02ae72c2632f8d"),
            ("nt51919-nt51929-nt51932-ab-merge", "69b6086976d6fe01b2320df4e41199734f72335578d36934d9bacf10387b59e1"),
            ("nt51919-nt51929-nt51932-customized-merge-logical-candidate", "1dee27c6d7ad25269662b55eac5a1fa88b01b8adc1bcbadaeeae0dbd7de35ac2"),
            ("nt51919-nt51929-nt51932-shared-facts", "8d214b985da301e115553f88702290867ac2698e781c82c7579bab50be5dba50"),
            ("nt51923-ctrlram-replace-candidate", "3929da48b5d8b31a7ee7f6bcbef44009a90f85ca85709274bd4f4fc8e1f410e6"),
            ("nt51923-nt51926-customized-merge-logical-candidate", "64c75950e0f38978363f099cf20ce6d5463c36785f57a4c7928e579b798d21bc"),
            ("nt51923-nt51926-shared-facts", "e4e99efe60873f07ee230033aea175bb054bab9bab1a7730db6c57b85552b94c"),
            ("nt51923-standard-merge", "4d1b570c9488c2df2e7124bbb48dde7da39669aa2ea68ad3d9e8349039a2d703"),
            ("nt51925-ctrlram-replace-candidate", "72c0c41c7f9899bee64e88ad93612e032e2d7c253d196c71ff1d3a25ade68e7b"),
            ("nt51925-standard-merge-candidate", "0fc350f63782e8fe9969aa245ba725cd0de7c1e730d6cc81aa2fe43954198645"),
            ("nt51926-ctrlram-replace-candidate", "1bf63c86b469cda4e42f9677a8c9a81c9dbb30e2db6f050bca06e826158731be"),
            ("nt51927-ctrlram-replace-candidate", "0fc0a4350e9ce581864d101a83ea31cee86f9e26d108864c14119754c0f8a491"),
            ("nt51927-standard-merge", "e82c360843bc6d6d8cc154e22d680c2145fb086999043e884836ad8bf9b9c656"),
            ("nt51928-ctrlram-replace-candidate", "c3f9ea370256f249b2cc2307b5678942a3ded72d9ee4949bb36d96e6b97e8a9f"),
            ("nt51928-customized-merge-logical-candidate", "910af005b23e7855d82e80abd355080fd58d91bcb03242903bd2880e5a9356c7"),
            ("nt51928-standard-merge", "e7f4fa034e59cefa80f438e8633862cd7975687d9ae4b07fd48555c6150dc386"),
            ("nt51929-ctrlram-replace-candidate", "bdec5096348bf27252da214b4d5367d36978d0e2c0a5ff3d7d37ca20151c30d4"),
            ("nt51929-standard-merge", "10428e02b26e3b11492abc36e4cd56fa84576eff5f2f02e9738f3c2638cd4eb5"),
            ("nt51932-ctrlram-replace-candidate", "ea6f55985f60ad7cebdfbea89e2983df66537286c4ea6f1490ffcdbd6d1214b5"),
            ("nt51950-ab-merge", "72379edfe3f215fd9051984e330c339769c81a1df26fabddc27754bf8df5bc11"),
            ("nt51950-ctrlram-replace-candidate", "8a0c1b7fa709130447295cc410f6f4fa68b41a54dcb0b206da9f4c9dd1114532"),
            ("nt51950-nt51951-customized-merge-logical-candidate", "3b9e2081c8378fe26488686bedbade3a6120d70b7c796f9c2a6da786ddeb127a"),
            ("nt51950-nt51951-standard-merge", "a7e32c2cf73f78d3a5e02fe20a50001582a40508db8febb70f313bfd9dba603a"),
            ("nt51951-ctrlram-replace-candidate", "db6b837fcc3a7b6d0e99cb86761123699edaa5d011048ab4cb1d6e64abafc088"),
        ];

        Assert.Equal(expected.OrderBy(static entry => entry.BundleId, StringComparer.Ordinal),
            BuiltInV2BundleRegistry.All.OrderBy(static entry => entry.Key, StringComparer.Ordinal)
                .Select(static entry => (entry.Key, entry.Value.ContentHash)));
    }
}

