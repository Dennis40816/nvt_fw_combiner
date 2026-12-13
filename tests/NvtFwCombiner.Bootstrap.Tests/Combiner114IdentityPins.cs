// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
/// The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "bb60a79845fbb6f252e794b59be49af125582b3f39c45bdcf0893c47c3cc6e59"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "d6d859629b6d2493e757d239e89b745453fff4abc06a88865aa62adb02cbde00"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "33d51edd85f0aaef59b403f2d867b497e072d3677d861c151197cdeac38ba515"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "61dfbb681ba0efb4e56e798fb2a248f22e12ca1a534da149cdd7bc8b84f9f4b7"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "1c3127a15fe8990d30a655207ef8d6f5b80a3c3f4fa655178c425c21d78ded20"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "e853b420cef54634d34929875729b376188f62aa6cd48a34c0eaad2f99c5cace"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "78d8a1955116fbbb51bd318b8567e14d349e8c51c9651658284fc30f2694477b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "1b04d197a9e00a8ff9cc24624fb2e850531aaa186f92fd0c16dcadfde11276fc"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "4126d1798805db0f77a12b357f498fea53b3ada12fbccd040774c41fd59b6b2c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ec3e84e20d1cfaff6acdb127867906e69e57e55cf98a191953f36a6df53b5c3e"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "89dd0d7e8117f9d4f33828a4f089ec8c6ccfbde71f813fb3533bd1d9160a00a9"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "901a8a5f4e6105f36165fa884936a474558cfc39b236b608ea7b4b0762ded00b"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "d7e0f807a83dc863d52dbf3ae225714d046c0b98167126f3edbc64987475ab22"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d316606eb72dcde30135f73b96aeef67f5e39f919c4da56a16a1402f77e2639d"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "def760acd7175805a89ac594d9fec3c5f2806cf016f5775b67a017bb78249c96"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "61c5f4f78f4f662fb84f6d7a37ef8cc173f5b7f7445e8b92884495ccae45fed5"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "dcb18b92e16e74d8646da1b8105f412307e1c574e0eda12e7c864bffc271d867"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "0593ffdfebd5708e6204727a5a657df96a98916234ef96dd383529dc687160a8"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d053ffeb9c5f62f9da4c6a9ae779440c6acd9818cac3924e2c27f0db419c9adc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "fa891e55a8f5b193c9964b3b38ea9065556bc3c26c5cd293bf1f25637f90ba9d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "5c829ce20e2fede436f461cdb14cee25bb9354690bf36f1059166490014f63b0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "86d863427c80118f82cd70978437d03f40d8182ff69830c1c303d43febc5213b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "9a66b3a49429441fb5179f4227f6d5d13a980da7791450c551deeb634946f64d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "fdf6c0145da6e543d3ea0592951b50eebbd1a1b91f44f04e93c6c12dd83d62ff"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "ef89c14f144c751180b42dd3361939da60fd02baf7aea77f4ee4267b2ac3aaa5"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e0f473a30ce7439ee5b3b168ca030f8f345ad206ec0e0aceaed3dcd8f40f8adb"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "2329085f0123234de594a2ae18c69dfd8080b036ae356e29fbd047be483cd920"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "b8ce71fed67d632b38464b6bfffec7580d4fb81fdd15cfe74a827e5555d26c81"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "33b13683098eade62089b665398b7793ee8a83328fd170579aa30316ab6e02ac"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f0dd00d40a7c9e08898d5af5ba479712d92e9647c385ea1051cd6153c35c0662"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "5b99e80175b2628b64c3cf86b6b58ca84cb215a41f12452e71720f2a04eee394"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "744f59db295732bffc486d5a8f0cefe9c31be443716156b7c8f90da2f555a70e"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a21401026153ebbeaf6679f4d12f0f24fea1416978058aa3cbb91ba0d3029e1d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "2d5a63873a16f2474586a88f550bdb55efcdd522eaa7882eb609fb4286b9ede6"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8702f0271179d197bb4a4fdd05f654bc89d1736403de9c250d92494e3c3af0dd"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "6edb9f9175508afac2a7a5b55f6ddb2785a76622b8ea9dc56106e471200f975c"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "1e367921387343444ca2206166ae3fbc0756d24f903ffcb63b5c0f12b4a27cad"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ab1177b55f99b140e52554e63d98b30e26bf0ec14bd560fba85f8462feaa0f19"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "a6f7b68f5413f772cb3566e8642b9c71b61602216804e6a318643fd32feee12f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "c703a45602f0c9af6662b54221679f8eab86d1714efdf80d1cfc636b53c518d8"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "b0a5d397a2312798bc804b6aeadf540d5e4de1c952264059d507cf626852ddbf"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "406080fe0dc2393d9a5b3637decd6e8c0b4d0ff557ff286bf0cfdba10beed937"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "cee60b806d30fa350db1fbd2e5cd85142f232397d6361c8484b4f29e33d8a19c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "5525890eb346a7894dad2e7eddb6034c7a556dcb2ec8e1683d8b528caf2ae02c"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "7890f644f211cb6c6a3a4c035fd0ec527632225f5b12fd3f6b7c0a0c3d006980"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "ec03d18beaf0bfb2751f2b7fa04b15565206bccfcd7638ad78a74adb2e41a154"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "0d1bdacb43dd5d7268f168ad89d3ffa5f19ff50a9725257c7a40d0d9de2e29b6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "18e2335efbd3cfa222b16ba218c0e1c19cf800746ecdaf9d6d8355cbb6c1f4ef"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "6dc97dd8bfa022bd16631953ae4a9d86da269ac28edb075e085a36955613d4ba"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "d72a2384532e0f8a50dea675b4832daa3f8805945a99e76df161036cc1a80fd7"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9b9ee171d766998510095472a68e08979b4ee1b94f41fc61cf251f217ecc1871"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "6dbbeb47ed05f98f6ae2ad73ca6706ec4ac668fddc7b81e1480fecbd4bd28366"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "bd3563950c432e4812dd24712a90c1c23d7b9b3febcc0769e14790f289501c76"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "14b2c3d54697549844da31df1ddd93f9adb9f61ffbd8820c25959be2a5899a45"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "c2cd60a630b5a2bb4b3774eec3b2e63e9af7d3a2e28352f1875cd511ae99cacd"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "059abf300f09d812b6d8d772b1c8ad7c13f8571307d714b0d52b05cb6f72bbe0"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "3bd00fcbb1b7aeddbfbec6d24d2ebddd8e498c8c5ae9734f388fd62a242a5729"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "706e384aabf3bc681c3b4e64be1b7f568921f3ed1d65de3fe90c37e8bb927c8c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0117a792d89d8258291dbea87be907ccc025a32a01a7165c12b35d5adca79751"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "6bd3a0ba3392c28ca5fbdbfd88e94a8a587f2d005e72631705f1f440df9a3588"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "e6a96e3519f76aaa6b494cccbed8eea024a7905b3e015c6f2af1f4b283269701"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "91196c38a9f6dbc07e9a2669041fc69118adf849f292f0a447b98422fe960a94"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "a0df6ff9d909a99a36a5f589850f6f6244bd9a9eb44d066141d4fe2345687b92"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "1dcbade383f1074a8dfd535b9a6bfb5434571beda7c5a35c0be4529976897e4b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "682de90c7adf1ae4fe26aede4c45bae96fdaf3c520d83a9bb6ab4ec1da23ba90"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "8dd900270b75bb548ecdcde35b62808f7cf0d7a7c111d13f1a0e7372fea9753b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c2539b391c842867a8fc50f3e47fe10c93d392a74ab5cd76d4bb7310f73762a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "11f9e259c42220b0bd157c9f9ad68773f7e09f9d3fa9d1e09c30b968091be58b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "1f082e648c2adc2556420455042009fa13c8bb1891c7eb1f9e57015c2e486f9e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "39499577564598f7795aa0c9d95b5221e41e0dcdc36ca97cec58c2343f1dae21"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "ed6dc2e6a3c7faa742584ad3f8129a90cffbbe170130a8e25819979df64195d2"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "6dd9eff7300f5fac02effccf499bc768b67f355faec718206b743cca1288a4a9"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "d66ca1c8446732b2f465d0a1068351b0f2f7ffbfd653f6e0185d3048eddff475"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "927063dc53cf5820f38d67449949896cd06ba04ab359206d74265e560f6baf87"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "416e1768b106ea594e787b7dddeb541f03fc2657339d36f800b07918f5eed9ee"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b8eda8aedb60a3bd5de28b8124a21a6cbdc3b09100f11d948944e828db2cfe56"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "cc93ce3ecb68537269c9d8c52947bb7e546e366c100a1710bf4db4be27905b76"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "38798be3b643d4ec3d471d31cb481103eb5ecb8922818482fa176945ff3ce82a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "dea4d7ea18edacfd519870dfc39bf61e317d7c3a17575cdbd7a503cfb97f7e85"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a2d64361825951584681d3ad81023c1f38f2a880f372940fd86100f50ffbf5b1"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "9d870855974ba0f24c858525b920f05ceecfb7e264442e5581baf8072df741e7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "4710732274503b8e4e26aa42700a07516e1a8ea2952f9be82d7c7b164c13343c"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "a572f8e37cbb3481bf328ea728d9fa105deb4cc9eda37efe64d7a0d304424eab"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "f01797c0353d334405c3b951b35e09098d248983c1f3e030d6f0b246c16fe98f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "67d1a4f70f42aefe8a0b0175a1ec0880005ac6f0ae9a97f7bcb7499897583841"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
