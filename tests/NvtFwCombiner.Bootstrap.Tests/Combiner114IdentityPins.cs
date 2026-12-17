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
/// Item 45 rebinds Standard fill and shared IC identities.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "afbb1355fc6772f6e68619ccbd44b369b1a2461f6af0c12bf234009bb566eae8"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "44825b6ea724f5f2e0c12069c5330a84334656891f9192367c6da05a1f8bae54"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "893538444b5e0564921440627028c665396e112452e67b5985f63fa092f2cd59"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "fef32f871e49c1c71c070c1220adde8fb7a648dfeff8279aa95c623cb7734976"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "6a12bb46f9f51598480bc2c828e94d900cc0dc55a2b3cf5909951e728a551e75"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "c43bee0212c26de0977589de3e17b37a3de65c47ab92e58b0e71519237b16baa"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "7120df9b7ffb316a1b90f62a27fbfe066271e7474d1d44f32669a9a1cdd3b1c3"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4b80a3b6ef0d64dddb4e975336f5599c11953478312cab3bc998906696b2ef67"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "5468559fa36a4de87fabb246b3367e3a701c674f1a0aacf4c1c6c294aa7d9fab"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "75d63ccceb64356310cb7910bc57b184d0d523aa4819a6c26a7c2d0b6f0cda47"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "fe8b609eff2e4f625e3d7baf1ccb67ecf02f1df89f14205ecb18f7d9388a27b2"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "63d87e651cc91869913545ccf6c9057ef1fc5d2e225fa6f578c5907d820b4415"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "fbb9b24625d2fdf7f2549082e55338978a40805c950c920985e07600fceba7f1"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "b7e17a57c614796825d8c8bd1260a3117996bd39e48dfc8618fda79666e82418"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "0301750829a4259a3097389df852b203df0e9b26a59334f5caf4603338d63d27"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "27e4ca3e3b35a7b951126185221d6244c68b9b0032608bb225a6b3a83b57757f"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "9d85b33b46efa4705269e3e3d6606c980a82c6aea67971ae605eb062bb77a9bd"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "e8dd1244598017af5aabc652db7590970f9d208f795cdb28912ecd2f0054473e"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c102182342d544779067269e99ed291375cf70f3523131ff3518630499392126"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "26ae027390bfd07c597ef964f6869484846d7fbe92ea00173c54d9dfc238ecc5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "1e5a234ea31736d7607857fa7b443103c0a96933b69d68a87944c66cc727f2cf"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0def710b106868b922b3e8c0dabd8633f25eb05cbf7997ea8da624d3d7391718"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "eef4f914372659ca1549b38c679c2eb84d278f5a106919782045dcb2cd67e44a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "dc557fe6d9023f52bbf7d43863062d5ed2ac19834421ea6dc65a70ba850fa221"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "e5e56997de369a29cb22b699e2759126f9e535ec388b58d9395c6dafaecbe36d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "84109033d9276729a2abeb1e0d19db8bb053bedfbdf0f4c9f1015f42b0998bc4"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "df064d8c4b8c4f2a953eb91ad25a4eb8883b127884b6a2a5cbaf6a560659a4ee"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "7f7a901d392dd43f378f51e5eb3110296c1a6e0e7fed21947005b3b79e9c0042"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "3f3d9a5967f77ab317e662909f977d2ab034e6abc8c71972d615ecaed597483e"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "fbf6511fc4007fee582fcb8c2f6b70a5eefe20d791d4bc7512452ce722dd88a1"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "86db93b309c87476bcf564293c55ee563e62bf59b020141c6fa383d9ac7620e0"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "68f5d6a6b18eb3040c706f63d2802c02aef00a10a11f76020751a0f96f7eb5d7"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "77f16fe548519631f9cc038171cf86b18f30247eda5da29db48f1ce193accd1b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b01d680c9e89a067871c94d23ff666adc1be7543ee80c56224f9f562a618f280"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "5e7b5b56af112d7870356f2cc90fa81157843ae194104c1a7250253e71e64d4f"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "c73684e796806692b709f9acbbbe9c49943256dc115599c0916626a73284b553"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "605b997b4d22192af97454e0f9b51ad457e00704bd52ae0ef389226fca20e347"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "2132c61218e5e404a261eb85befa6ad42e8a3efc123b5173868a88c0ae7cdc54"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "bac185683dac0a41ec5a85b8df404af3d58ae3345daf1087b6a0f0abf8d2d58d"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "0f29c45607b25abffb468e7311a14922ece6cfb1a3a2f968e207a55bc2849d64"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "9be25f256a0309a6f928f5c0174dcbdb605309cb91b526e8ef9f2faefe575ac7"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "02ce641cd3db26224fd84ec728fc9115ee16c9c7f8f05cb38ac8a0f4b052a936"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "5ba3d458db9b0c8fb5fdbe9fdbafad4d0a3f29436f656d606aabce352d056529"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "161001d374ef48dbcae38bc84193e999262efd969ff7518a2c9a60b5dc60d9fe"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "27a33a88b84bb0f4b363ba9b124e51e8f8ad598f58838f7b87ea18d97300f0ed"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "5910b24dd86b2a1a3bdb61dfb5e87f3a9398c2f1cab0c4319779d2051c1d419b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "51467b9e20e1b9082b70c5a5c355430c23a365e35e3ae3a55c992544a0d803e5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f206999cbdaca80dcf26e0da4d12723841010b0745a911c6d10613b066b3c938"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "066c2f6ea25c6aef35c912e649c73a8a1fd7e79939edcb74b5dda527ba8f864f"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "692f70d2fa7ac90a57b1a404dc41f93f65ef688d912c998b8f656466695d972e"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "d9ed6937a338343d6057433116c2ca74d7021eed7cbfc6b475a31758cec28314"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "a24ef4a6ab2db6519990eb77f6a16f3c372006bb3c29613f768957a40b3a2e09"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "d356f335f4b8a846d0c74d7ad318b70693d709d5b8ccf026d0fbd6b3b4ed82e4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "af8ddc769a32f953831a8acabbc9daf15ff5fa011ea3a335345aea2f7e44debb"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "3ab2206ea3068f3dedca89173e25447e3ac54065b5fa4472b9ac5f953f0bc813"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "461bb94a5ddfbc8b804ab1fe4a79f850d3d860f0ca3f115d40e3c7089da73090"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "21df88bc38a521c59b3f1b901cc34c62eb49ccc0255d6927b506a06fff55c3be"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "30a1d17ceafcd760fe4e7b3956de256cbc29b6df5ad613d53ca7248f6dbff9a7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "358547e4687537b73249d0f736a6c3426b506637ca879eb6f6e493692b8180d3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "3ccd3e0ebaa8944a9e25327538015c1655868169ec907c9c83365af2406d9d85"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "35b3ed371d6bdffdffa2eba97b7119d25d8e431e726b1a9b44bdb500ee90ebaa"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "d525f68c94728f069f71426db1ad1cfe8f87b1c38d0538266d3e142b917b0015"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "aea6a128b6fe463be451b6895808f3ce528ec46f4c864fd341ccaa65f954fac8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "371417ef66b28bea266297bc49fabe41d8e39b0f4a4866d210daa52ebed9e78a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "c30294b6823b593fdac34a4cd056c32bf385944b894fd52bf246a57c584ec48a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "f430d4017b29e1449eeff02ff98e7a0d2e1e7549920f536189a2348ae613708d"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4d35a552cd1ea5cad4f99033323671e67ce456f7e615202beec3657e49273311"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "55229833ef88199b3b923ea1d1e2e6005f7394afa81b44138fc036df537c08cb"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "1eac11a538a71a479400f181ef1c09f0afe611968760dd0ac549ef9f2e0d07c7"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "06cf0ee2107c51b79b0901945deeb05ad3d37b7e7844b1a91ebc44aaf01f46a5"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "db847524586b841eeddce969a3b1aefaff5511d4425dc4967ef1546ce45b616c"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "b8d646646b61d2513afc4d5091c8f6fd93820849841d28907d73edacbd3b326c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "239337c1951dc94ff594a1c14cffdc3fa4bc57cef3e104c30ba5d37f6f76abac"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "01a372f7003dd57ffff234c24b5de0b873b7129decfd1dfb139de66b44f0f88c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "067daf949d898f4e2a9c6dbad3d20ed495afc99b70a5b02e768e624c89abb46e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "eb21ca45b287f2e9a2de537085e30569d6c190054381d1da4d14e01d2f013cfe"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "2d45487a27a8be0b3448bc8f3bddaac7f765c95503d7ba882dbd72900f893d25"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "589d15dc965a0858f982e1b8093296c1f436b3e16df90b844c95b12390879b6f"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "be6cdb5eceb9c6155ad044b21d11e8ecc7ef3401bc43556f3df53f4ff5fef083"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "f4eaf3ee7ffabb7cef25c349656bc3db8e558dc9f92f962c57206c289e7dfcc9"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "db018842c5f87350bafb576e5208b76a733b3458d9c002f09d344e558b2a786d"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "4d9692d81aa9fcafed49cb6c4ac2f862234a4c3ee61e7fb64baef922fb88bba0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "801129854408b271a06522726ac543c52b6323b26fb7bf5de267b83fd7175c4a"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c93bfef5f290bfe36e752f563fda8b8cc94672a03f022a4e43782f48491afda8"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
