// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input. The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8c9ad819a7df6d5df9822060d7981b40f2f8088589814904af65debbd7a57ad9"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "70c94851e6cd9cf08763e9b9f84ffa8c507f5185d79bbde6465cf1abab7d8a97"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "942694c5bad21436e4cb4de87cf993731d7917831c024c31d209c38b49f9014f"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "1686c5725f672ffb96896c85c09a2e0c8e7c4e198c078f647cb254ad12240ac2"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8fa2b9c8b5366b2e963e110ecaaceea17a701b62ce414ecd8b90fef57c2d64da"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "4f399452835eacd965fc613cdd2fc75fb6937bbb78895179e8172ac098cbfcd6"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "28bf9628a4ed84e6ba3783fe52f1ab7edd370b1b2698b101baa39a42bffb711e"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ed663680b79b891060f289efa086c45e172c3eefc57bb4e1093466076dcc0ec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "de0bb98071a45382e8bd5e4d7f8c40079ea1c3c647980027724bf8f58a3fc3be"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2f9ca079464831d0b50123d92776b3d7f5ea5cf8c322310b2bf3332a5d53dbeb"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "51fa7b01ddf248fb8e479f121c5fa74e81f70188c710261ecce22948f2b7b4d2"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "3dd356765e22aeb66d4d6072b33fbf27980525d4fb592c0a716502eb9aa66da9"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "c16efde2b31d27b35e746792efefe0d0ea2312120ea670e093b267ef1e4cb8f2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "43868730a2899a199170ac65444ff3a2b55b2c144bc22de1ed3d6034183541b7"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "a714bcd2818ee93514824359e3a1daeea3c4e551f458808f29f6e7c4e2ecd1e4"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "3fbc821fa503746484c585459738cd094cb6eb1e01362b1875b7f1151e9178e6"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "99ef55e670e1ce6935f0376bd47abc83e956a67cb85356e32342afa8cab3f230"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "ba5f3f961967935a630f0142f6cf2d38cafe7dbc711bbf2fc6a1dcfff67e6c1b"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c60a96998b9ef908b217f73f37c2500c8e232f68af6a713fe3adf9b497a94f76"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "592798b545c68186449e2379c59093837fb972d49b6aeb9e7aef25bfd1efc91d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "679dcdecaa4ee9ac15876361b560c0261d728bce5029db505234ea46a51c4b04"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "7e5a6737f5fcb702f2a1b44e61bbc16be949926e2998fcfa9b97f8ad9b0379e6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "b0ffe93b9d283a093b5736bd91fb7b51899fcdb7361bbec3f08576f6fe9712e7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "bfc8009dd8791baf06fad68d4ca5f678b7a10e7461aeee9bee166f453a37c6bc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "c66e4deab5ef044a76457947b2861566a18156a0f9da22abde75bd8ddd9b4994"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e2cbe582ef641db18958dce073a82f2677f6f8919383b16916eab77b471affb3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5dab6d6370230357e53361bd50370fcfd7b196291afb9ebf7bfe8fc0d7156043"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "e38b31d1ca876217cb6c8ef57e36800c097a5121532dd6f09d932935934b61ba"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "85520746028eefd55a537a02d0694e44446e5a038e250d8c8ed93d487898fa3d"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c847412ecabd5ed5c145a6d6f8826d12de3643ea2db9c1c948f784dbf2d6e381"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "4762edd63a62ffd01956ae096082c47f2e033093d4ce8a4753fa32260c32f926"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "0df16d5e357a43aaae3d41f02cf19ddbd3e6c48710dccd96e1b8d307e6e5023d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "58d696cacd9e3561acfb63c0cc1f9246fd4c6a174588cdc00bac2bebb8564d5b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "fb34917b418897cee3b7e427c9fb3aca4a93c4377f73b448afc16942479f85ea"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "9ac523caec6f7e2a5d5e7e736a489eb709d5e811d8169793305f41a92b5ed28b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "1b17966d5be659949cdd04049ca966f5cd9242efd98de8246754118a765d5959"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "ae89673f5dd28ede2593ce38b9fbf3e0744915efea69e90389110f66bf605320"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4d71218f6034b518e34b009a5dbe9c78ecd4fff4543e1daec217b0f5672c836f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "daee81c47ce016642c187bf6ee71b6be9b8d95870db8a63516af6df2a213d56e"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "c14d562bac8a353dd4d6d78c0933ed322717f8ebde94df086de617b4425d9ba0"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "22636f1579d54a502d4981e0761135b019f24b4c7f38cf767ca4edffe378b353"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e6df4c118edcff8691af3c5feece52aa7657a804bbf39863ced6945d8c4a64fe"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "16b061bed5ab192336d481f30d0ed6a5b2f42f00d89575dcf7524f9ae9d0e951"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "2c2df96af5e24798a3d1db25b75f1e22f21baa1ef1675fa05922298a0047500a"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "68d377bbd8a2c569081118364b4472b22d71ac534b12e4d96245e6a7c4148d23"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "eb051fa5f5bdaf9d63cb1f296a08fd3d40865ba9a209a07c64cadccec1ab8029"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "a697306df7833bdabef0375fbdcfa3b2b20967b63d8cecdfbc2fff4d81ef3ad7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "a18db0cafd8a297d93b80a9cffce701bb912466cf691f36021c959f3246db476"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "e4f4339e82be8c9c717df0f2769e74d1a8a0f06222160d585f0ce2230ca1b51c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "fb2a37c0cba1ce9de110fb08f572f38081ecfd362e6a91a157ee2d90ba192590"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "8be157f52e4abd53341bd6e438cdbdb239b7f3dc83f79a8dc18af425baa17a20"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a0822e9c0590ddfb814b58004581c78e6aa8b6c8c1ccf23dc00f214a098b007b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "5b2641ee10ee72ca636eb4e58934bd1d8e558935d516b3ac8d8ffe8630fa6e34"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "6f89c4bcef9f454434e6a3ea8c039a0e0cd2ab49163d2deae2a7459e89cfa519"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "fec68940dc3deb427000598a9a5ad415b78a75e90b1b9ee4f9cca02141c9c8f2"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "345f93fae0befbe5a045ae1a92bad92b830c7572fc0ebaa42a2621de60caa02a"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "a1ed6e3060b7d3705a9fce17a7f4c6ec2b21e478f9717aaf859170203dba7342"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "2e45b7b98b9614f2311f9089fd75f12c4fcfc13c0730ea64ccc2e6228b3a9735"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "2460df1459c4d19dda60ee6b36353a04199832e80a5c91bee3dd8a5cd9a9387a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "fe8887b8d8d32870da19314c06313289628df78ab605f834e0003dda8069120b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "448ae017d4148b4ab90a6274526282048b1a97a6c404ea711f2d9c9f1b2d52d7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "1b35466ff44bb8d999c7389fcf75b26ada3d3d5ce203e72d87b02285ee3b1d02"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "6044678d42762ab7e30b52c860b03b0bf1d553229d118cc8113f743cdab7a173"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "f014dfff45f23fdd7236f1bd395fb9ef69f4ed88cab8d60e62653284fb5169a8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "d9919f787b9e094108dc12c3ad6c4e0b9295f599fbe7c6d06809eb0fdafe55cf"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "372112203175a24d0b4021a9b363f9e139f058f737b4ce7cb6f65cea48963074"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "fedf2d64c6b7f98e52408aaddb9dab676410439a99f633ed20138cd1b549fc6c"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "5dd0ada1355cb4ff8a3662507fe72293ea867d4ad5e07ef6e500b3c95db90208"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "febe4b7c6b37c85e3a0e854c719dee2aaed4c59a3aa91fe862cf2a3db1530abe"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "1e98b2f10bc307786c36acb7d031833b6b948e0d4db41ec366b3856aecda773c"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "c3df0e9762727a7a79cac104b21b03c06b9f078c9c290fada523ee54c6badf33"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "6b093efed02301cb26ef733bb37fcbb12af0018de273ec7a491611190f764fa3"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "2aeef20fd78a65cab9d9aee43a5501c075767e3eaf5898adbbcb7480f0b2c92a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "4ac53bf237a732c471a15aaae3d1500bc7c23a58203f82db134db77dbbfe18bf"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "d69037f89390549fbc75ecbdaad6e0c7ece3f8100ca1406e998ad287fdb2314d"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "28ac809f347daf1f6632e5ed68d7474538f367cb18380755aa7642091eec55ed"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "cbdd7042351bfd285368c5ce03f8ab4946f5211957a41b846b9a31cd1dbac07c"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "ad58674bee00fff214abf0fa108123f31ddabeb357d612df966e3230fce829cc"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "b9e445e371d053a89645f5b1990ea1be56a24072da7dcd3bf7882ec1d469781b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "1c5b2d97394b137d83f9893f67148e67af2a35997dc97c98dd503ce14c60fa13"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "df72185f4b40413471d590aa4a7dd08b247c43dd6c45ee197a4723b68189f062"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "dc2a92bac5536b159377b236494952e59d91d50d4ebfba55c2b3e57c807cd669"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "ecef0f99d612dda3b65440edb7a1e2191575262fbece0a2271d0a512e22f4d96"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "5320cfe328e4bfbaaa3c5b2d4f2bc8e51b506be1cc61949eee8c7cf9daf4a997"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "48447a27278950aed05c040472e8d5899209f1f6a1132e257589096cec39a1be"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
