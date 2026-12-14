// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
/// 2026-12-11: the INX vendor options files change the IC tree digest that CtrlRAM Replace identities bind.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c266895bc7b6b8b35e71e9e1f99fce01a3f935e67f87c6e4bc63cdb5f13a9ff7"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "4aa424fdc35a8b78d717937b7c16c6bf280d1900840acf5db964bf52abb71a51"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "e02386a04a62325c1c2b262bb910536531deb92c8a00dc0c58149c134af1a7c2"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "0d3f25a74940b2c2f7934a4cd159848d27332bc425d4f81aa6b7b817893d8a1b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b59a4cac058ec3581739e5c3a4800f5960c48ee19c5a1535671ad96651f56a36"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "826a476be48ff00d2100561980704c64edd3cb4c9847bff256c8d10972aef0f3"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "78d8a1955116fbbb51bd318b8567e14d349e8c51c9651658284fc30f2694477b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "1b04d197a9e00a8ff9cc24624fb2e850531aaa186f92fd0c16dcadfde11276fc"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "4126d1798805db0f77a12b357f498fea53b3ada12fbccd040774c41fd59b6b2c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c1b487a270a1817152551c217e5a3d125a14f4bfb6bb8a03e1d4d80b41783880"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "ef3a8b26de1b636d4651be841ed8b2529ed10e65574a1f0149dd8fb25c299ec5"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "901a8a5f4e6105f36165fa884936a474558cfc39b236b608ea7b4b0762ded00b"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "d7e0f807a83dc863d52dbf3ae225714d046c0b98167126f3edbc64987475ab22"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d4c5c7a66d79e6d49fb7c53f4abbd1d7cbb9c7761a8657881ea853676088b8e3"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "4f39b2486191fdda903a3e5532dd708d759318c33556516e032f4633d4b4617a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "ca0f6c87321366de4f620d0ea6dcb40d66c2900b2d454c6ae3ce7d9579e3ff4a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "0b4497ee9d88650321da74af0d07684f35eac23150f42cd6a6e0e2d0efa957fb"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "0593ffdfebd5708e6204727a5a657df96a98916234ef96dd383529dc687160a8"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d053ffeb9c5f62f9da4c6a9ae779440c6acd9818cac3924e2c27f0db419c9adc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "062dd769a4942d7a6e180357ad220c9555c11cfa37ee5548d97503d5bbe7c8a8"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "1a1823f8992aef2b97586f4ad61fb9bc96fa422598077552e438ed72625a3c6c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "4ed0f84c63cecdc16cb2f733e7315a10e0d46c7f1e9118800733d709959a03a0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "9250542ae465d87e094613304b8e70452ef868d860830a7eeb7ad6e7bf964e5b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "b2ca64a76bb0bb4b386323b3b6fb3dac3732f9bf8ecc1b6317bfcb31645a6222"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "6634d6f00f1614181abecd58d4e13529b287ef5206a3d5e7d19139ed369bf159"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2b48b2da2af72c4f3aac50aa50e75c0081793029a4577cc7276e2f7f815fba50"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "21d7f5fc4098fce69292be3669e5e7d57bb8c156923b810cbfbb641bf2e8b5b4"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "b8ce71fed67d632b38464b6bfffec7580d4fb81fdd15cfe74a827e5555d26c81"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "33b13683098eade62089b665398b7793ee8a83328fd170579aa30316ab6e02ac"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "f0dd00d40a7c9e08898d5af5ba479712d92e9647c385ea1051cd6153c35c0662"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "003a9ff9dd3a52b17bfa831f98768ba1c5205e0638fcef8475fc8891342f0cb9"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "a18c2f9dee4135a88687d09a2a0395cdc54e54540dd56a516550805659cd9fdc"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "8023f247e54ee3587359dee68f5cbc9712a0c4d23461d5e357e93f55ce173eeb"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "cd15d32adff78a0e4a0dd9fefae239936a2ba425d8a9fa815d1dd3a4e1bab931"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "6d4e4fdf07a97ae4798cc2a14618beb7fefda1dd51b2c0bc75064c06af5904dd"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "81ad069744040d3769955e8cde0debe9f20fe26b77309d7a826d74a3541d9a88"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "1e367921387343444ca2206166ae3fbc0756d24f903ffcb63b5c0f12b4a27cad"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ab1177b55f99b140e52554e63d98b30e26bf0ec14bd560fba85f8462feaa0f19"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "db5c43c1b54a480ecfd62e99ea88cb81754f94fcab6229383f57a5001c4295fe"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "c2019c5c6e9175f2dbb2ff973667558876ad3c9a22b27ba626b410b6060be349"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "b030be3caf5621980781b5d03efe42720582956d8c37fc705f5562921c0360de"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e4c0aa54eedc20080b530d627a915d17913a69ef534d1443e7bb16e5c9ff4930"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "5fb76344b722f0306565418a89b79bca5272252a42ae9d3e058a1975b66ada9e"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "b578e35df067e94dca6874868b12956cf7ebdd0ac12100f3a07452e2bc3a74c8"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "7890f644f211cb6c6a3a4c035fd0ec527632225f5b12fd3f6b7c0a0c3d006980"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "ec03d18beaf0bfb2751f2b7fa04b15565206bccfcd7638ad78a74adb2e41a154"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "0d1bdacb43dd5d7268f168ad89d3ffa5f19ff50a9725257c7a40d0d9de2e29b6"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "34bf17400c9d8a22bbb708f57f980578f85167296f82bb1c8934263e74e0d07f"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "dbd8c816cc6f014df2ae49ba4c75b4b80a0d26f5f848c6adc8a6368d08c63975"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "05fed0e52decaf7c0698cf3bbfe919a17bba61c4dfe5132cb0743bb30ff04018"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9b9ee171d766998510095472a68e08979b4ee1b94f41fc61cf251f217ecc1871"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "6dbbeb47ed05f98f6ae2ad73ca6706ec4ac668fddc7b81e1480fecbd4bd28366"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "bd3563950c432e4812dd24712a90c1c23d7b9b3febcc0769e14790f289501c76"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "90dc2930facefdf7d71ec88845b423b7f3a93aec039fe3e53c9a0d2fc002c57b"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "4fccfbb5f88ab090707a86be8984382212e86a121047e0957989abe48cf06dc4"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "059abf300f09d812b6d8d772b1c8ad7c13f8571307d714b0d52b05cb6f72bbe0"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "3bd00fcbb1b7aeddbfbec6d24d2ebddd8e498c8c5ae9734f388fd62a242a5729"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "706e384aabf3bc681c3b4e64be1b7f568921f3ed1d65de3fe90c37e8bb927c8c"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "0117a792d89d8258291dbea87be907ccc025a32a01a7165c12b35d5adca79751"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "7fa8530060d6d1e50b42cc29ecc41dce05a574aad043f03b25bb1df20b4e3404"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "c7a0eba404d8557b21702d7f3ff66afad2e95610cec12f4daa8bf6b7acdd1be8"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "4fb8ec8e4a13a32c9b2ab36cee3e6fb125456b899f316346f16936f6f1259e30"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "ea934cfbc080f873dce5e8f82f7b08c922acc9a3d21ffce21e967b5d48c8a36a"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "1dcbade383f1074a8dfd535b9a6bfb5434571beda7c5a35c0be4529976897e4b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "682de90c7adf1ae4fe26aede4c45bae96fdaf3c520d83a9bb6ab4ec1da23ba90"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "8dd900270b75bb548ecdcde35b62808f7cf0d7a7c111d13f1a0e7372fea9753b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c2539b391c842867a8fc50f3e47fe10c93d392a74ab5cd76d4bb7310f73762a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "11f9e259c42220b0bd157c9f9ad68773f7e09f9d3fa9d1e09c30b968091be58b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "c02a6a3c089f5c958d2a2c9529f85a93947e289f055600a2f78be710d519f006"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "eb2d836ae8b55b8725844aae63051c519507bdcc807e6e69423b254a5904bc7f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "d717bbc97c0a2c165d90e6cdfedf6a46f76539218598143885e3f403cea7dd25"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "cf34c03e516cb6a67e8c8cb170cf7393b0a4021ee3e17584bd0373b41f0bb247"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "d66ca1c8446732b2f465d0a1068351b0f2f7ffbfd653f6e0185d3048eddff475"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "927063dc53cf5820f38d67449949896cd06ba04ab359206d74265e560f6baf87"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "416e1768b106ea594e787b7dddeb541f03fc2657339d36f800b07918f5eed9ee"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b8eda8aedb60a3bd5de28b8124a21a6cbdc3b09100f11d948944e828db2cfe56"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "9f469b210efea154a8af8bfc38d6e27e82fa40876d5a439b86ceb762652e481c"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "a6c588cb6f7cde648979ccd3b6cd52820b32fc2bfc8c4c0a8e8f773c13b0465b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "8f702c17b867e6e08a1d1c3fb7fea175526708bd55dbbc6a73e13e2647e36d85"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "b6d29b96db90af9dbfdbe76e882b6cadccf76b46054c85a875ad1103b65c96f3"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "74598f084a977dc54b68516a3b183abcd7fa3c9c14d52eac9f4c8b85eb6d40a5"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "06da98645f54d3cc888d385c466ce13634c14e51f63b0c4a9a0b1214f70f9e79"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "6faca183825121c1764bb30487baf9158fb8ffa10524102e3438146cfefa3df0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "f1966973860212e1e101600076f2cefa10503fc9cc0a14770f33a426eb6f51a5"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "71d46250763a1fd371182ad998bd04e57118124efaf73efaa2ef9af26c223da9"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
