// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05. The task-base fixture stays frozen.
/// </summary>
internal static class Combiner114IdentityPins
{
    internal static FrozenDictionary<string, string> BundleRows { get; } = CreateBundleRows();

    private static FrozenDictionary<string, string> CreateBundleRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("nt51917-ctrlram-replace-alias-candidate", "104120090a3f789344d88da26796be144bffd3013edbde7715c748f5ad95ed5f"),
            ("nt51923-ctrlram-replace-candidate", "73174b6fc1268ccac61c3fa0c6d48d6c42689ca4a62fd116fc6dfd81db677717"),
            ("nt51926-ctrlram-replace-candidate", "a5e095523fcb5cc24a23d10054d5053cf772f2b854239e07c549a799ef74f12c"),
            ("nt51927-ctrlram-replace-candidate", "907a36fb672f252b1dd8fba3781aa0471cea169a88dfb1717f7253bb0616ed70"),
            ("nt51928-ctrlram-replace-candidate", "1d95f857dbfd31c3672c0573f8b0e25d9e207b30eaef8ce599153d4ce264c139"),
            ("nt51929-ctrlram-replace-candidate", "5b42fef1406d65ae61b3d84894a710b6bf8aff9b9fb89f0ee9e13fef55abddb9"),
            ("nt51932-ctrlram-replace-candidate", "d0e3792ee626f7bb164dc9cb216e0e4b231091858d8895b0d8a589057b3a95a5"),
            ("nt51950-ab-merge", "6e0f7f03bd0cb8634922998d6e19cd163ec8ce9c8758aa80b7d094792a5c122d"),
            ("nt51950-ctrlram-replace-candidate", "8cd807d737c031b3001835b1a7fd2e52fab4e75703b3a9f888f93aeb3128d0b8"),
            ("nt51951-ctrlram-replace-candidate", "8c1a829b82c9e308e80ed6e67e149e68920cdd037f796009d20dce1f38730ac4"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }

    internal static FrozenDictionary<string, string> PolicyRows { get; } = CreatePolicyRows();

    private static FrozenDictionary<string, string> CreatePolicyRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "3aa500656811cca9ab67b96437069c27707c74de48b026ef223d3c9fe90a9052"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "8578ce5ecdda5579e3f7545ea02628ceaf7afea52e954648b292522618b399b7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "894aab916c98971ee298534a2d6d298a5211b1ca04ee0f2f9c943ceafab4c3c8"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "d116149e450110bbdd1171c5b2dfc53f55a0a6ab4017983094937806c01e15c7"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b96a0cb66078bc2303e40849a12ef3d2a8df0d13385cbd5646519fdaa561ea03"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "029f700f14447d331b633c8633dac9bc5d35425b6de72fa513dab72b9962f062"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "7cfeee21d10bcec880fc6eaa264f4546f9f5437b1ed796ebb13f312e87b21dcc"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "dee3308e1ac2a9055bfb9ee4c406fa6f94e2f293deb830c9d6359ab482cd5ad3"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "6ea4c7c226cc3d66324dd545fa8c8c8ab559bffb73ce149364c762ae433f987b"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2044c4fa872e6d007e4c407ffe9a4824f94d235115814b7940f862a1ed6ae338"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "0702162033cdc1e576eee0b87d4722970cf6f811adc8adc35fb283b37ebcb613"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "89f6ce94e9618b8efd9e103c06cd12364a030ec51f689ae7397d49d0d98b12ff"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "579c73a2c07fe380ba0d535b9181fa21489c8beb77bf195405057fecfeb81e8b"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "ef0b416522636b9b81f8fb9160d914f0ea57507d838eba30cc5bcacf465324f0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "fa0985c4f389caf15ad8b491a7b7be19d2e7b720bb06b54480ff199df61b3860"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "8678fcf7981070a0964dbec6d15fa62037c593d8daa5f738af5fe4e56842bfcd"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "3624cf3ea5e396b95d8074454e4465c10145ef81f2828b2aa9585b82182969d8"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "4f0b48c03ea6d7e47eccad435031d3c925dce604cffa6fe056e27e2cbe68e750"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "e8a4082f18460b57902f2d686450b92436420b0f77851cbd949ac5d170c88e23"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9b3fdbb21ca63cbd6f89af61359029536fa4e663318bcc6578d64ae3e5ebbbee"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "d6accaa2b704a08aa1a8205b6fe41d83475b7289b6e081dc4c6a843b95cd3d23"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "8fe5bbd1d851d2e5ac936a81fbec28df4d52c3dd29c5ffc9d6745b6bc370046b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "1349a5db05a183e1817f2ffd65347531c7ac6779928e748e9bf6c624f4ce634f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "8a5c11af16641426f9fccf14277415288c5c1ffbc83fd0be08e9b208a592ca7d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "f1160ffbcbe648fe3d426b4e50687e23f0dc846cc5465fda107d9d34f1e6d044"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2d471628a46eaec81c6400d61b2dce8d09c8b7a5e42b1320aff4dfcf1b37bdb3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "8c6d84136ae2097a071c30ad1b8a3d6bb718dd3f1cafc70973bdc390c75592eb"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "132dedd06841cda252ddac8b5ba3daa5dbc79d7ade7ef9aa4167734bde98101d"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "295db180dc20bb75cee9133a72770520c051808da7e3675835fcc7ecf177eff3"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "1211586abb322f697ae49ed738a7d66fe44b559d75d701a13035c970bad0b58a"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "47b7ac1e91573acbf8eb345b1c501b8ae076da4c229e8ea3a462bc9206ea2007"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "5b6fbdcc90802c9b16519a507d4a0398f60d1f2e88cff1628efc4f12ca661d83"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "f16477c0cffeb4b22ce36c7e9e783e70d12a0c17a4a7ce920dcd0e14b52eb9d5"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "421ea4e37690c5e8f70bd571c4928addacbbbb8029cd3435f14bd82d14346652"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0dc817af4ff3bd214769bd201bf95c3c9bcfafd30d784de58235c07a94a3827d"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "77e7817cb61dafaba66f57f39431f5d82efe135860997fdcc75320ecb27afaa7"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "c3e59fe7077349c6680f7afb44ae0646bc26fdd73d17ecf78569dea17b2c525d"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "002409ce885dce75f1dc9984c90c8b25d7dfded646cfeb009ab19b91847a4815"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "beb5f9007cd66324f5919a29f69023bc657f1949ec81eb150409024606c3324b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b45affabb1e009349f46cf7680df37e3b9c91a0f8db22e4f37fc5ecdebaa2959"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "2eff67118c5852510d00a4463581812199b40e8f40e992fcd8cd42e82e6742a8"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "aa64ed1a093e1a5016184f81f1ea31967448f2bd03b53cbfd7640b30a0ad77b6"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "ef2c18802f2b5ff8651efcd3179191128d932c26dc2d1bdf8c8a1aa52dda058f"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "76d45dd93a5e89c4f982d1892117e10ffe016f6d592f19f82c6c42ae61f26091"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "817ce7de787af9a993d5dee57bf1ef783a900efe59acd02762cafb3a82704e2a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "474ecac43dc9351ae65c0870f47e6b3dd42abde22e5c39f3d87ccf0c6e2e0260"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "f4b3ce4336feda1b6fd0bd2c9aea18f13b6e4e364607ca02fd989d038a55703b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "3253b6b2dc61b57a25e7d5a7d3e5ad8e4d354b8e17a6a75923622f519202af14"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f384d89a70eca2c16027076c686df2c623d71559b07b3596e8b2a9ebddca6896"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "03522c93dabcd81fc421d16ff0267d39a83e0f45f74b42e9260f964dc6ff0736"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "f74446398f03449240dc7a1bc5e995efd8d01bb62c45fbbbe050327a12c67c82"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "89ea270d08a11ab1af9908f4c43357f03db1fc6162dffcda4807c945a3f2040b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "e02dafb48aae01931000adfbe466c634f834e41895cd0988e6a22f8147ee5587"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "c9b95bebf21a5ba90db89ed1014b4d1c6ea989621a0e8d300ff0f09c2d52e5a1"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "e566e9b1808f3231b3c82003271bd7a42034ffbbab4c1e30fcf7ffe8821797cf"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "632335dcfbfacb1f25e1c04f9110042fbb7066d23ec018b86cea3a40ab7c9fe4"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "7abc671b112aa10da5e85e54001235bcd25409e840f9355fe3655a49154e996f"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "9b6f8434b0ff26752889d8090ee345ef117c64f559d1e2954cc247d0b4b05615"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "83e2b55fede420300677615aedd9f7a209a32170cde759270133c4a82cd3da6c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "0131090af4f8dbefa2fae9cf1dae1961607d2fb043ad5b959c3340e51c8ce064"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "b88fd81950f86cf2536dea23bd157966c3a21370c8a5d9e8aabbab2a50f16b92"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "e54523f93d49b51305c6e278b88b976bb3622c5a6eb186120dd40f3345638827"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "6c81524529c3ce599f4f2ab063ce7f878c0768eca5764986018fe59aa6155d38"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "09bc1642b42a21cc982a5fdf6ae044b350f40101694f5449f3f699d37c54ff40"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "d56b89daad11b993b54792bb9f199a2d54c3efbee0f12c14933bb251d9a1dce9"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "88e0981b443afc3e0531f81d839e020b80f752d8e60bcef0d8dac7325a40a84a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "38823146f24e9e5d0e3f61b7cbb0d3c4da1734231ff7de9aaf7c42c707070c82"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4c27236cda0af8e06aedebbb1f8f828345c82271d96db5ceae42910ba396000a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "cef8df6a85ec5d951150844090b88ed4e181ab708c97333c2e970b56dfd0b2ae"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "4f8a7b60cca24442839ffe4b40dea919d4196f52a74af5d970c476dc50e2e3c9"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "53b1f032b1242a5e2eaab042363002d8008020c207455c4776bff3bb1c137fbd"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "9404c8a9e9c3c158cafd30f9c6670c1d63448e58efd5f85e0c39153e4e297469"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "9325f5d9f70e7e0f5567da52808b4971f944516956bb5a677cc70485f66981f8"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "374220199c56b714aa68888a430cf5b2489c69507098b65a06b6347ad1889f73"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "f26d0f7150fcccbb8dfdec2cd95a5e992f44cb6c704f5d9a1fd27f84659a1ef2"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "676f49ea58510e6b46e3a77ed87ad7e0a25ddffadb4c3842bb6d6ad68fd34337"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "0854b27ecb8e928279aa7af114aeb3486b681c1fc02c43fa53b4ca5a7aa81f49"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "c32b4480da9873c82d0f34bf30467dd298d876363cf33e79a46d05c46f6b0ecd"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "14faa269c8d06eec856ceb3e4a27bf71a2846c188e782244f0c69820b454423c"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "457e8045fa6f812b8e0a080acca59dc87078e13c29ad3d90ce67978ef0eafb6d"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "f9f38c9c6bdb034b3f09b8e3fa6bdd2b8eeab611bf94c4be43629959796a7d20"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "12d300d16d5edbfaa45db5fd34147bc6a6dfc992b69f3de964e6c90be8f5c863"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "4b839f5a13e5895af35ce08385a754da71833655975bfefe3475dc21274a8492"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "8309ce7e90d41dd6f5ad70b09c5bd650994f41e8c2db9f2889831ec56eafb703"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "8a8ce2500b3f058d3980f744701206b2892c42531e49a16e9b69559328293d09"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
