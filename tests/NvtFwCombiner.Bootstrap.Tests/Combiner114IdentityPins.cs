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
            ("nt51950-ab-merge", "56b21ecb88827f395b3f7cd3fec8e177c1498e0bb9b988e0b32baaa71d2f2113"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "51808a0b64d22ff028f954f40018a602af085c62b8c49fbb44b1d5ffaedc6770"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "00afa0227ef98034cc58d40bb370341cd2a56d6842ba7c4332f5c0b88954c234"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "7dbfe97d96042d625561f91e09bfcfa543d7c7fbc4c5e5768052974b043f7af1"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "8575338b62a68368984e23236ca8920f05bcd0fed9174a8c2f7fd20043837801"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b9f334816ef8e0962ffa468ba88b8ff67e1e07a413eb7290f95767e370062a05"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "dbd97cc35464e1ba1fa6ade277e0009d985adf335225a2ff41fc4f08a84db69b"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "28bf9628a4ed84e6ba3783fe52f1ab7edd370b1b2698b101baa39a42bffb711e"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ed663680b79b891060f289efa086c45e172c3eefc57bb4e1093466076dcc0ec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "de0bb98071a45382e8bd5e4d7f8c40079ea1c3c647980027724bf8f58a3fc3be"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "22f02fdb429104a73c1ee52a37c4ebf9a92aa82e40c4ece2612c422bd6de2193"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "f48128b89312c8e63b6cfdd6f5e8ca8701b58be47ae09c49fc5edec9fbe31144"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "3dd356765e22aeb66d4d6072b33fbf27980525d4fb592c0a716502eb9aa66da9"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "c16efde2b31d27b35e746792efefe0d0ea2312120ea670e093b267ef1e4cb8f2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "35bbcac60162645f77272600840b78fa728fc9beb7cdf3f7038469f05609c54c"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "75670b5de84c246757535059d2a6080e635029662b1859bb444ca86bd15306aa"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "aee5f6bf4c7f08442593ae556819a36bc5026c1bc5796ba0a18ec5a4c52bc423"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "8a817f772332b1596180dfceeb00d3b1f29cf274c7922ccf0906e7ba92fee303"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "ba5f3f961967935a630f0142f6cf2d38cafe7dbc711bbf2fc6a1dcfff67e6c1b"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c60a96998b9ef908b217f73f37c2500c8e232f68af6a713fe3adf9b497a94f76"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "01385173cf05f8cf1383492ebf38983ce1bdd01a1fd737d4e8a3061017dee61a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "26253404a1dfb914df34b41c5ef4bdf6b29159e7517831b932790f39d469b4cc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "4e63f3592bd3d1f0627ab15f874f5c970333e9810ac94caafbd6c1f2441b11f5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "95b433d9831cb1ad628b72872ed80dd42fb37dedbef27367355a0781a608b0db"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "2836097a664896e50a1f742fae5bd5745e1a6040ef9532ec61cae5a6eab4ceff"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "6b6db175a47093b4c637b55651d89793386b9f90ae0b775f7c390e9169694d20"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "c803e33ff4a5bd590085c859e0b86ef769cb837ab88263b36eee156da53de36f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "38bd79822975f50192f2971f3a8096c8121fa4c65bd16173136d2f9f7e5f740b"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "e38b31d1ca876217cb6c8ef57e36800c097a5121532dd6f09d932935934b61ba"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "85520746028eefd55a537a02d0694e44446e5a038e250d8c8ed93d487898fa3d"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c847412ecabd5ed5c145a6d6f8826d12de3643ea2db9c1c948f784dbf2d6e381"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "eaf9ce26754cae3ddad217166be5f85a7c910b68c70267bf8d8eca3408ee9bf8"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "087aa475df3f8f55317e53f0249cdbbb945cdcebad65f595b6700cb24eabe304"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5dbe064271e78a4a9efa553cd00a5ef27cbba551e9a2d9b06ed6824ad0719932"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "06255d6992f1a40623d2a8912fc20cfe6fc085fb6b1fb5dc1f5c801ee3d8e113"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "be816d22006722e0da4b2f80085fec2be067a2f665f18a60e50a6c2c0f2bbed0"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "29cfd13c027dda842274d1f180bf00e35ea3e12b77d0eeb2528c15cad4129d76"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "ae89673f5dd28ede2593ce38b9fbf3e0744915efea69e90389110f66bf605320"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4d71218f6034b518e34b009a5dbe9c78ecd4fff4543e1daec217b0f5672c836f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "e69f44259c62d29962961d374f508c88f0c926d506333b0dbb38ea1efca2fbdf"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "6d1aa882bf3ccd9f60449a96da6132934a8302129e46c59bd6c7de894d5e3025"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "a612464346467d6d877383f37c034ec5f77888b70d3f6335ce110dc2bcf903bf"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e0a2725e30dd70d8cc543cf27ff9a71f68852c48a4311e2423c1c5ddb221e49d"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "f2d59933f6cccf68f42c9c8b44fd46ba190db86ce3698c65f10c3bac9ec49c2d"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "719723e17bba1ae8b108bc151c2004e7c87979c819c09b74558cefdaf0bb2b5f"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "68d377bbd8a2c569081118364b4472b22d71ac534b12e4d96245e6a7c4148d23"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "eb051fa5f5bdaf9d63cb1f296a08fd3d40865ba9a209a07c64cadccec1ab8029"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "a697306df7833bdabef0375fbdcfa3b2b20967b63d8cecdfbc2fff4d81ef3ad7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "fbfb6bff1439a0fca6d3936094bcd725d445bc4ea2c3df475bef725db4456fdb"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "9d011e43b929805eae65ca36a4a2de94346cea2b403ed1036213d9b14934bb59"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "844acd7acf757ef00be1acc9d01a3925583b29a245f8b9e453755cc03b840fb4"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "8be157f52e4abd53341bd6e438cdbdb239b7f3dc83f79a8dc18af425baa17a20"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a0822e9c0590ddfb814b58004581c78e6aa8b6c8c1ccf23dc00f214a098b007b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "5b2641ee10ee72ca636eb4e58934bd1d8e558935d516b3ac8d8ffe8630fa6e34"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "6b38e5e09356cb51868b0703814b98486cc63b7260471c6a6f6f2cb082616777"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "2f0a8d5165843f78a4a76c722d2ca23397a4f1cecf4d8d4085a9efe177dd0d54"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "345f93fae0befbe5a045ae1a92bad92b830c7572fc0ebaa42a2621de60caa02a"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "a1ed6e3060b7d3705a9fce17a7f4c6ec2b21e478f9717aaf859170203dba7342"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "631f9dae7b2306d13e49c3ab2e65a5f2a970caae00734191c8844c10739af0f2"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "2465af4372dcc003a4421979ede10cb1770680c50d403f2b312c5699eb32b2ae"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "dbe71aebcd759e890531ce92c7d499383dcc745e6cda02e5ac306b44d79c9b77"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "481f43dbadcc58c9cc6252dd2d3360570b2d5a128321c24feb26c1d7e8907576"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "b2d198b60f0c9f0b3e076db0f01d1cbd3536c28345e304b6b25b21d366e0d692"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "7e210ed3e20d49c153027776a65f4247a3c8421b0f61732ca1b04918745a33af"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "d380326755efdf3ef884453fe6e967e4848a71f245feb6e5ae7a8fef286d9911"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "cdebd090be4d32a7083cdc52a64061cef31df27646da2fe71e5bc273deb65de7"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "7b81424d553dbc2a37463ea32d9fec9b3e28665320f90e7dea6d17cfdc18bca3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "0bcc3deb92d201b72ec9883528230973dd2f8c5257498a3d2346a1f886b3773a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "f639c60d9d990c186ababc2088d2c7656e9637506b734bf6e79b9ba07aafe9da"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "99c01c4e2c6b3d849c9de7503feea713a730767ed7cc378666313f1e7579b7f9"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "970620ca5b224eb79ed320243a51e58d6394f26397c4cd9f23943807b3df3dcf"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "9590a063a525ece4a62ffda8a08eccc2877a0c9eebb951167c6f87d441b76957"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "578cf6bf1438d26e6c981a5acb30e686ba0613300a1ce83ada8897100c1b6eb6"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "161b9edf1c287fa7f83c9e57a2dc35ab74e0b45b40e5506d4e1287c8f3c03cf8"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "24fa38cc4cd448a6e9f0047e5898a4e736f98b7a12b1a2586f221473632632bd"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "3a2823b6535d5d347ca17757f04b52e7624245368628a89fe76cff67599b3277"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "776fe1e32285f7921a996b322dab4f4f963574791430abbebffdcaf251f5f5f0"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "7218a327d6b6d302c23f8f1ce5e63d2af751cd5c7140409d3a91e8df2b65bc0b"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "4314b24f1ab6f0f2355baf2207e2297a503d62b3484117e8df0ce49a56ec8671"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "ed62f0c3e3fa5e2e88a5bb79794ea80f24093bec3556a0edc7b96bda62d795c7"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "63ebe9ee7114d63f0d8afa9da0f2b6f59a2fffe38b495e1903c6139b39a4e6b0"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "237f5b35a5aca29b46e66f7aee4130643b64ee4825985941ebf71fefa62ef8be"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "71f41797fcd3ffb1e831abdf37f341c2d13f8f2a0ceb6af706c7cd1b684b65c3"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "c1ca1358475d5ef77d11aeaeea7d97b2fe0bf14ff5b15231fb913db80439ee9a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "288b5b4180bdb0c8437b84168784bf6dae718227564b16b8b6c0b0ac21c59ca3"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "b458b23f96dd21c05bd69605cd404b5aaed7715668c504a26a6b921741c1f479"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
