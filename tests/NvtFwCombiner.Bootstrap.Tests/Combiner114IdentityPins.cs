// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations. The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "0c20c2f8ca71f1539563504d41bb4a2c01a40464c2143ce37280bc5236fa93f1"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2abc16cf5f07a1b1fc3c90c6e38ed7c79ef6dbb0af697178cd21eab66b546e90"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "135d59239a840c12283bae367e158148123546ef018122c6ad43ff68364223b3"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "0d9f933de93d1d067550bb50714f08167dde488f879a5578c737e26182a28fb8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "688ca0a186c802cee3cea67651c02d88ae82e184561eb282112e86634ea4d8fc"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "d21a6aba1f258eeb0a86730e2de5da394e309af38bfdedb3b2791038bed9d2cd"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "d718b238c9383001a9069765675b1292a828f39ae57afb36cb66f0881048dc66"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ddfadd6d4c25e3fcf1c62273c39c9dad4e713bc480f69a61e40aaf0db207f05"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "586893a8d0cb84b2995f22ce3d64163eb72b4d14caa6780ac406f28a748ade65"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "4beee013dc890174cfe6be2edbbcdfde2789df355ea742c5f6e36fadf750a6cd"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "10890530694d87b1bddf720e0e52e79d9a41a0baf18a59f71554bb6fcea436e2"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "0dd19a4c96e57eca998fbe608c37310eaaf4b9cd907bd958c5aa459bd6fb83cb"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "eaa9b0fb27e2ad5e5267017541939c0243732b640279e4eaadf1c77087e26241"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "0789a6a5eab273ba155ab2795f30812a20d2cf397bc3324250fe15219551f59f"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "1102da0c258834c01195a256cc5ba68c0d17827b36523353a1a03150f92c1b9b"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "a360f9b19c3f3fdc95326133b5c2ad883e835fd8106da8f26ceb6e0afa11e7e8"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "5cbe9f8e19e1b74729ed4c64e65ce92bee70853f71a76daa3f96cf7eee8ecb63"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "1879c5fad8b5d054f5447856ec6ce4408e6cf27690c712e99037168e92197805"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d1fdd110f7b4e6023889b5ca730772b8cebdf0871c5d34d34304f1413e345a6f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "5f6d6d3950bfc8613b92c393b9f7e4c20ed65abde5a3d73e7764bad4f4f41e6c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "8df940df3454720f69764b308a90c6909701e089f6a3cfe5ab98b9c979844b70"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e85eada3baff518fc21a63a40efbdddd5e07f65f90c0dbcca0227ae17f16d326"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "15ac303b847164bc6c02e71e5852ead35ef50476330e5082a6e1384353c4d0d8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "7e2e59f67290bb729afcf96135672df7db82d39021d40dcf15e0be0fee89c18d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "b1ed4ca1378e3c25d4577255c702b5e6402faa23f4d545d937a8ce503865c31b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "20d8736458ddd730b644d88b6e422359e75011433b2d5cab2fa91694e163cde5"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "ad5312523f0f41143951ca98179152ce81502f32b073e20525b702ddc14011b0"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "368c9f4d0ee3db091ca37f3b1fd8c02a2f917f2afdca87e8ad3de6a3842f27dc"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "246a3fae084d4274a19f1c4d947187a9f2c914648c0a553a747230b0de56375b"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f35ad1036f6adab6c6c1c8e047b918cf39d3dbc90b3298d5c3638bfe10204830"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "2df9b362c29b953df766b1004209c766b4344b6fef7d01ac85f2ac16f4f12097"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "97e148a88e9b72df32f71614108dca4a632aa197633402c89a810cf8fb75c42f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "92ee7c10b83f058eacaf5e4baea40f08a31782aa2e3173844553311b15565e97"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "315606bbb1de93de46d1fed78be6d263b37d966fd670842b97a78c292ac4103b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b5f82e2e7a091108f6fb72b3dc4547c977e60105e56713376ade481b068c2253"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "82cabe0dee231121581ca842f845efa00fe36f0d4577306a363c3e5a9f55d583"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "53e8207d984d2f1ffc46fb5f637ce5b5ca77f3cfa89d998eedc63a747e439522"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e7c1b82de075ca1653c38927edf3b7a6607151c4f4dcc5e8d8aab9ed4b2ce3ff"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "f266742f5476f1d6d92e963abb40c040c4857ab193e9be328d8d1b9c55ef267b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b71b486d3af2be535ffe69c5bc8bf454344fc3181efd550bf43777d18f0cf839"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "0c4b34abee3e8eeaeae0b5b1d2e6503413c5b398da9d8646a34231825cecfe71"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "1a19ee527814a1853e1784342906172f8ffb6021ebf13a8a16726e257bef17f1"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "98102191424f2bb619cc26df9f94b623e379ff631598787bb0d51fce65840b5e"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "1ed9d1e6b3f7fbbc1dc3007ebac36a88a2ca4b760dd7498b22536e5ac9f58580"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "75a168d47c3eaed4e5d84ced1dfc116ad21e755e30eda362771d6db363aa46e3"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a14aba119ff2d56b5537d90ceb5c434c4ecaecc00b54b46ce499ddbc484ee9f9"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e5d19cb8785adf4c83fd5496fd70ae6066c4927780481bd7ac3cd5b7f37ce3a5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "30a624e146e551f5e8068af5711847cd1bda7d1d402989f130356e7c464fa6b2"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "a1691efbaeefdbe4c87460f2eed2ff063b71d89a61e531a91f3c388395dd0ab1"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "9568a7df251272e79a31ba93bb0034f8fd66d386ad66efed256354cf4eadd8be"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "444d6794c4586554ad66fd1e20a87a5de958f12fb148db8cc8b8b8f86d706736"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "d3d6f77fbcb648e3ec6e3b6fc4201a8e7997afbc242200cba9c748928cae165d"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "217d1e55e1c8ff2d1574854625e67fcce8fffd2116b8bdfe8cbb6d584d8660df"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "05f7160dd7fad7c0521536379b5acca51341cd71a8bff6c096bad315684b3671"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "5e877b6ca691e76ddc6d7d4421f522b5c9381c112a6e544a851aa1458ccc8a72"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "905b00aff444cdb20b705b39ea8cd55d81019f03deb363e74ecd2bb8623ddd81"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "6ac7f5916bd118ca12dce30cf56baa830fe161e30f376f594ea133ee27fb79e4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "4b44c2132b66fcbc2c712f1426a3ea4fe0ca7b6724cecc1ed85504be2efb3e5f"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "9d3f113032b27f8a37a6dafe3b9cbbe2487624756d0a251c511bce16e4e8dba6"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "a46f6a6dcb5e5ae5c152be956288c42e0ee2aff12aeff24885444386b320a69d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "5f54751d53b67dd1f2e3af319e6ef4db6b6a9fea65e28e5dca20f4569fa47876"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "fa2d8fb00aa742d1cde39a0570a6e324baa9acb2eb10e2b594409c8b154602d6"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "4fdf44659248bc6d17689cd27f4c1100b0a3c413e636c160211c1309c513a1cb"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "3f04c5bacb59faa54bf3050cdd868a4b8b238f4d6c4e3ebeaead9720d354d44a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "477de7bdf830a6edf90f8ffd2f4dab9025add145c943a614489bc0d0f0ba8f45"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "dcec40c46ef4e9fa40df7774d60c190842c0c19c3707611c9c7aa6017195ca84"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9a1c271ad8d680ff66ec3e5612bac44022ecede17daf62bf065b7fd5b03927b4"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "ff2012bf08848a873dbfaa9869153ba8b1079d8563f28e73365ae3c9116afb06"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "7484908dd9968fea25b899f8b1d6c276bc6c942ce7ebced1f1c81fc3a465dbdf"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "947f4d514a278154ddf4777e7a9ed94cf01022e0d456a6ea6a5630e90bea07c0"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "ee81a64133e9a439aac69fc247d62858a3936c23efaccca336bde4c62a7277ef"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "1503dd59452b7ce9c7bb90aa508747829a1380e3c8908146fe748a78ee6dc709"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "3096334d8618bcea4c963855696657d9a3525021a454186480ab049c7a64468b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "7ecc9561c5d4ae0784157d57acf9c80f1ee96ed3be1f1bd221b4c95279a3ca83"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "a94947c740a83bba3a22769a576b337461b9e54d7ca3242fb0a9fe2c66e3d278"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "1793b414cc863e9baf1bd55efd53f9be425a35950c6342e91fa3950217e02c6d"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "435e6bba4d336a8dee82e288a6a3dc6d3705fc19c1594fa02a24f918e64a953d"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "ac88e8cdb1574f11f31357396bc81db16c46e9a69e1522d183fc146f6e4e541c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "1587b26509604e993ab11bd84227e7de834afccf3f2f1e04dfe92325a2ea106b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "9d565ecfe81f492e4d04dc63b7dc63651b33d9bca736a0fc5ec1049edb0e5734"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "deae7f26ba86a292ee0e9529b9f999409881e29c007cec88b42ff28d6a901990"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "216b33894a8ea3219699d11bc2ad533588344e207aa0a9c1154582a9abb794c0"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "50d848ca02f5189f2d3b199720258445d932133daf3cc5a7fd4217a107669a8c"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "6ca7f16940c86371c42c7e59c577aa61b462079ab8fccf56f7bbc996416ff921"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "ea16760e0bde76a26de888336f3ac36d7fd5b9a56b25d52d0f085ed910ab8bcd"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
