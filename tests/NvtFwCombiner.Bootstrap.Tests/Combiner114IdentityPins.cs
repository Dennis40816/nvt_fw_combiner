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
/// 2026-12-12: retire one route and rebind the retained IC tree and NT51926 bundle.
/// Item 46 rebinds the shared schema and renamed workflow. The task-base fixture stays frozen.
/// </summary>
internal static class Combiner114IdentityPins
{
    internal static FrozenDictionary<string, string> BundleRows { get; } = CreateBundleRows();

    private static FrozenDictionary<string, string> CreateBundleRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("nt51917-nt51927-customized-merge-logical-candidate", "16d0c2c6851f7f296dfbeb06a0c79088be1ce9231df75588523c6216ab80700a"),
            ("nt51919-nt51929-nt51932-customized-merge-logical-candidate", "8af3b7e8e7be46a7b09b946e934ca40fceaaed0cf710dfc28436f679b8e98e13"),
            ("nt51923-nt51926-customized-merge-logical-candidate", "e42e6dafdaa5348c13c8dd8427e6bb13d85b1d3b4433b23737a8001b37477644"),
            ("nt51928-customized-merge-logical-candidate", "cafd8e96c89637ce8deca7f4f0ee730e420957f1fdbce8ea8f3504e2150d6048"),
            ("nt51950-nt51951-customized-merge-logical-candidate", "5e9ccffde9807d347c48e1648940d2ff4f1d2edcc4aee5748a380a6d1915b1bb"),
            ("nt51923-ctrlram-replace-candidate", "2ecf68211bf8ddcbc53ddf456b2be03740068c7e5190580d33016924ae72a616"),
            ("nt51926-ctrlram-replace-candidate", "6ef90f26bc8f549e914b0d7c87bbd9a6df1a8590d049def1d59931dc66bb6546"),
            ("nt51917-ctrlram-replace-alias-candidate", "b11cad2784f985e0cfddc325063a21569fc4f7bdf422793ca22fc8dbce3e3e8b"),
            ("nt51927-ctrlram-replace-candidate", "d3d791223fd6213d019f722de97a953b81914ec53d6ba278df0193bfe8e86841"),
            ("nt51928-ctrlram-replace-candidate", "23fa4c1739820191962966f54742eaca4186f8dae795600723b6d477ee030fb3"),
            ("nt51929-ctrlram-replace-candidate", "cbfe4bd5a19000e3714e32a29040aef9d1e78a52fe09b5a884e8c5f364cc5b5d"),
            ("nt51932-ctrlram-replace-candidate", "cad2ab39e7025b219bc5ec128ed274e744c3e41e8031ccf2dc12909ed398acea"),
            ("nt51950-ctrlram-replace-candidate", "5a6b1f29042912cc0a78b2f5662c60e7889114c55b40ad5e886947ec0dde931c"),
            ("nt51951-ctrlram-replace-candidate", "a9c2df5b5e7fd2fc8aadfa3b573d334604064cbe0b55e156a054e9768a1fb7d9"),
            ("nt51923-standard-merge", "835fae771c2ab5accf1a4a0c874353c729c3ac3940faabcd43b88bd6bad6bc71"),
            ("nt51927-standard-merge", "fed87724e8be3d61d151f41c466d0aef9b677ea625bf12cda897bdcbb995ae34"),
            ("nt51928-standard-merge", "ab82a4902b9919be84268cfe1da4da69e1b5b9f112be5546d0d42bb41461ef2d"),
            ("nt51929-standard-merge", "0d3696faff09ac80fd3ae9ebfc6429e42c9dbf3872a5d25efde6d21d8c9d65da"),
            ("nt51919-nt51929-nt51932-ab-merge", "36bc9b99e5b8259a40befa86a2b0d08da4b4c371d977ed0edd4830f936436926"),
            ("nt51950-ab-merge", "d8d097e8279ced87a7e5919ae832c8e693c628b0c22f5e3761b2a126cb447d38"),
            ("nt51950-nt51951-standard-merge", "3ead03d24561cabf8461d64a2b83fc3d4c097bc714c3f07472f3ef238c383e31"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "5ff1821cda05db061921f6dbf180a841920562ee779fc93067f441a776522224"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "e36b02cebf65c4a662d80954f7f42f66deedc1d1163afc9912185147cad8c2cc"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "84fcac55f80988dc3ffdb156c499a5e9476d60289847d0b9c24eb8edfb47355b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "5121052370a7ca93c0d1ebae637b5f8d7caea16057c78e21b4da9f7527637b9e"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0a9dbf80bc9057edb8bdf93892e7459533b2a74207cf59379c9a4c67dd5c1ec4"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "900f130de95d136a55400611572230ebe1ab1f8c28b33d795cc5033ce354143d"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "c6620b293b2fede43ea30d7d32793f4167b5a5b4b632e73f5ed69ae5b84fefda"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "963c76d1f775c36e394d36ce20df22fe72faef8a10e39f9f52255ca5f557aa24"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "7d8c859421236adc95df154b885da632c83f6ba4ad1cd4522ccb4d456dd43f16"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "d6854738303c1efca0dac97ff94b8dca4fce9c0452d0177ca9a373d9ec950f60"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "dad7d0d2a01c6fb2b062734575eac74c6b47b7fa418d68ff841c67efacd5fbcb"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "cdc7d7907a37f40258f37b0cbb39494f0d6c79fa53b3d87d1d3af1e3570b8a03"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "cffbaeb5360295145e47e70100e98fabd64c552bd138fcd63af37bae8233fab6"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "623d34f7aa0674fc7493b1edf36704e7321486edfee45afaf0f9479914990390"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "5518c94a19444ff98c4caf8622c9cafb56d814ef9ea29bcfd9e109db25b5ff6f"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "c5f1b9ec0c271e41d245d3e8da7dc3734fdfcc15fcdf8a16fc062e37e1786b37"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "2d7b1cb79b477b9d11e65efadd0d81bb164a028f54bc9ad4730489f01de9d70f"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "b6641042dea190a2d3d328c7a4f3420b4aba4a99e89eaedbd3b202de1f00b3bc"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "1b3348abdfa137a599f0f4af247c65b936cf7a2b8deb66c3b63b22da2aa9c91c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "6f19d6bea4bdfbbdb409d534dac11aafb674876ae031d99ed6ce9351c2e8590e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "0cc501698a112eca49f4592b044ebe5dc4439c584fbc737199de7af3a0707c47"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "8321ca4767a36b958e4322bed401e1a41c8add3f291227f0b51121c53c2256ed"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "f9cde2ef29f91b1fd35149f505d46d5f7b8334d3e528fccc1381ede77dce4e68"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "87b858b2a84b09c62371b58688d204314ea15bf23ad521f9fe72914d75049a54"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "66a16bf6c0d3fb30e0a32985d32654599e33f9d1bb5a5e8750b202066816cde0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "777217e0838b9579f89779b977e6d42f044c51e5d4d5460e05f4cf2c5b971bda"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "5bfba7e05cc1c3ae68286ae9796b3f16f2d9fa0a02050f7c9fb56dd5d10e19a3"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "1a13aca54fba07467d29a58cc284ec2a56535b6c5346215893998897527cbedb"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "39e68022316fbe2d8fe16c76ef030e1a39ad8892bae56ebea0c18541cbe9cd82"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "6466db417f8026ad2fbd6cf86c20ce4e00f5167d7f42a914c7909db40991678f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "4c481cacf65bb6a3403e7c529b834549c21cfa01ff6e75446af4931d06075877"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "337fdd7910b85fe54ad21c15b357117baba9c7ddbd24867ce9f2afeb59ef7a3b"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "663622efc8ad98b3b7aba312f1c2cc78cf3e28a7225bf208d0638e70459849c4"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "a1c2d01b8d9901226a124e9ffcdde04abbad86227295b2fe352602410de2abad"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b40fefccbb6ad6ae93f381a3e6221bee32784141f930f5f3d4a29c243e3a31d8"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "ba8ec4fce2520b32cb50267f7d3c05d31164b36d90c5d4a20aadce2b5d1b960b"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "aac5b59b0305c7e7eb07405a8753e146de04edf29755d3587068f136c7df07b3"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "0383162eebf4fd4a1edfa0b27d7ca8ad71869e63edd61443458a7e146ce01e70"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "a5819e3270647b2714ab95caefa4c86a242346e5d28c0ea11e779d09ee38f108"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "7f5ccf254ed7f2b45a9b9574f9503f2bc3d86e205b0eb85a1a3fb0781af0e7c3"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "f9a4d48b50941754bee848760d6c8eeed0df9c27a1debc9eeba0982ea88ed69c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "a9de15de313e06d7e6b535114fa28338b465a980b4f76311f36992b7244aa72c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "a1b8672fc90279f6d013421df0c5f46f4b47cfecf8a89f561b2297557f201702"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "405af6012ebbf73e28c708f94cfebae05a3003f3eaba76eeee3fd0c5257a20d5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "8e1e02670948c397e53d7c9300d13151317add2363ce816a048f3c0f17dc7cee"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "c77a1c4e1ffed249288dce5199af488ff97792ee96fc48da41163c4e7b00d32b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "47221a32b9d3b4a6c0e3e43ac852ea8891c2c242c650a9263898cde29c7fa0af"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "591266ae9bb26bce8c39c5c5e91ace42b352d8b254ff66f53d790bc6a7a563dc"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "f52124996fe0bf6611aabdb6878cd78b65d073ca9c210d78f98eb6d73e88ada0"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "6fb6483311de07456a0a9429880b5728014223024e35dd8c896f2a97a11c4076"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7eb1eda8b2c6c5da5e6d24e55995c3ba4bdd88a376c02ae45865413d37e0325e"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "3265f45b9da9449a502afafce5d2495fc14f8c5213a3ff5fd725b4690adab571"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "19eccb221e583f905b42a76f9f1f101f85ec1071dfd9a093460cf799470a2480"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "cd93352deb2378797a50deb665acff44f6eddcc6d236a259803ef9f3a9f0cb23"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "d11f8f66dd825514c687dd4f3793d29878beabcc3364a24be274bb6627b39363"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "2ed1c49e47477fd6c34f47942c61efbe9820adfe05e91e438f78a4e2152c39a5"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "1cccf463f08423aeee5b24e5a5e0497cd06746c21600d10b92659084b0278c1a"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "918a6cca3e3c77e78744cd835983afc2aabcccb5e5580f8cf0827fb9e324184e"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "06b69ea14deeadf0c684bb13a6fe2317e8aea9ad68ef4e0f47d710b7d0320a6b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "3a52f6a5b773849e84e27a839cd0db60fce4765327ff6f906a2ce45263d5c7c7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "3d76d5e7facaade3e14f07117da200d3d9c223a3efd65e146835f9f4a8255d1d"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "a2d2c61ab8ce90e48d0b688fb124947ecf44b7574ce7deac700b84b97029d218"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "bc53c3035e2b92c6106ed406f4b6c7b27b5dd3235b2e5b88041816067134ee79"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "12a7b9a4d08624b89e6f94a873c52ed804754002c66959c24934ac6c9507d500"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "48635ea0f6f1e59854683cc68bc77065bc215a3ebc18d28cdda1de2c828fc723"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "76fc6e9413ae003adb8e9b23104e988fd656393a742abe695ba7991d956c67fc"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "f415127be5524b878d5f438373966ffbeebfb312e702339ec3e1e6bc9e8d0c3e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "20595218c55c193a9d3192427cf6adacfb7b8c515aa727a8a9db437079fac7f3"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "0b68de5558923894c1a8a738408c9b106fead44b00c484c494f04bd5279d8157"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "b1130a44d083939072771ccb3ac2e7a80819927b95959e76bf3d267cf82f2fc3"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "e737101ed2c5395e544d71ab50d9f379a725678219da9da40161323de0689f86"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "21e07ebc6aecf5d79711d33c728c7bbf99408a4f7ec86d995e5cf02c38a20f8f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "942af20595f59752efd021c9a655529cba01412a118dec2b80f5a4e11b1fe750"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "7ae77bdba4dd8d077af708de92f88d89ea922d484ace68ba859b3642a9ef248f"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "b43c1f28ad495b710f2380516e97da40963764e6be68cda3acf5659d16a750ab"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "83416ee2d69d65bb6f395734a09f8062f871e38167a06967d24bd2a3bf843b0d"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "5634266b7152e050ebdb184abfe5ea0c8cc6b3d12c4c748ecbedf7dbaf8de96d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "cead3f994b0aa8ad2b3c6b48d7664d58c618465d5b955e18a9bfe4ce2a7d24d9"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "568447d3c2bc841ecb0a5df6af4ab3082632cf8616bd7d48c36b11c853597044"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "904a7d07b8a2f9138ee43fa75a3a2f0f852b55b8f50e2da2efed91a7ca742985"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "4503820cfb1fee9fb56f87a06b340bee7daf5c7dfc1f1c533df67cbdde974a90"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "be69cd3a95a2542e300b09b1ecbac146b09943557ff615c08ed266a0cfbcd26f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "cac4b32c6953386f74484356e79f1f18773d7248d40ac774531a84cbef361d95"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
