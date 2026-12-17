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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f7e087eac0caeca67ecf835ef564d81f9267f6767b6896608fc8217afe1db4e9"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "46f3b81bebec2be64db04ecf2cc622f48f7e2ef80ade42fdbe5f3c13f27dd4f2"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "107a0866bddfd67915d97991fd251286835522d00de8775a16ddbcf8dd929bc7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "f979a5fe40c916253483cd2b09818c1c6a1c992c770c83407d1d47ca72eaa448"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "ef772e550eda6610090b10c14a563121f1d8f5b3654c740b240c2a7edc0bf864"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "be0d6f848bd5796073688716f1be1db6c3f6fac9daec16dc3ae4d2b495a05b57"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "7120df9b7ffb316a1b90f62a27fbfe066271e7474d1d44f32669a9a1cdd3b1c3"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4b80a3b6ef0d64dddb4e975336f5599c11953478312cab3bc998906696b2ef67"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "5468559fa36a4de87fabb246b3367e3a701c674f1a0aacf4c1c6c294aa7d9fab"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b884609bffd47419d88ec48c58f7987b10bf7aef54250372584612be27afaf8a"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "76b40cc0bb2d3424d186773ccf714aba14c5526ae6ea1e7c528637d0dcb72224"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "63d87e651cc91869913545ccf6c9057ef1fc5d2e225fa6f578c5907d820b4415"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "fbb9b24625d2fdf7f2549082e55338978a40805c950c920985e07600fceba7f1"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "7660fa852b20d855eb50e6026c2885424d632c10f435b6d0b8a625a4f7b54a27"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "759077d44bf8d537dcdd4bd17c05fa378c51ec82130f8a2cd7ec6d80181fcb3b"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "ba0615af7fe682d4658751f3db7db75f9a91d484d25f3c1fb1c68bd7a9ad5cd7"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "278fdb900b95d82111920914c776c6741353eff33d20b585631af2d72f09b48a"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "e8dd1244598017af5aabc652db7590970f9d208f795cdb28912ecd2f0054473e"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c102182342d544779067269e99ed291375cf70f3523131ff3518630499392126"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9a06f16c06aa772ece688e4b121908ad4117c3b9a7be23c23ac007f040b4c94c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "0d2b9142b54379dfa071201115bf92505af1da8b1436ff46e9079434bf432ab5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "24bd5218598501fef6c00dab3e9105b18c26ab76d1afeb4e34b3c196f32853e3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "346d4a636e570594081ed9d15b3db49a740794ce400ce953b92d2534dba3b652"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "fd4087556482fdb59aae6f6d55fade6b0e753e4033f9c6d70e3c9ebeab1e7235"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "0b0126c661b13e3738d232f6caba6d069a5c8a59e392676b17eb1013eeadc0b5"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "ae1c57c3cd4ddf58b0c73339b0b7a2941bfd0c6054b5d726f8040235ce32d790"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "f8a340aa24f164812450e5493016b9ef9785a523d5459dd87d8bd456e01912b8"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "7f7a901d392dd43f378f51e5eb3110296c1a6e0e7fed21947005b3b79e9c0042"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "3f3d9a5967f77ab317e662909f977d2ab034e6abc8c71972d615ecaed597483e"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "e3c1034decbc2e95ac6a5b3f3c8bc2620ebc8fdc2aa8fb44050e46d89daadb1e"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "88d1c1131179e560b9324999dcff0589a1cb352166cf2694b9d83dca1e7ed99c"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "14db2830bf2c162ba457dcb5f07f290fa0f8cf5efae2e2f6cbea2d7e5363d58f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "fe0ff4844530dba1b677e54c4b8ca0a9b1b70accb9ce71105023ce393045f44a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d0ca88f22bdec11b4f5c8ce719bb7b1a14b9a7abdd9e7db9a4f78419fc444eae"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "6588e0fc836021e6e7ebedacba7896798e0dc6efa650bccf81e4e27ad389bf54"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "c73684e796806692b709f9acbbbe9c49943256dc115599c0916626a73284b553"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "605b997b4d22192af97454e0f9b51ad457e00704bd52ae0ef389226fca20e347"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "db9a0d21abfe332b954a4735f7858c02ebff8ca427b7c2da6373dd13cb9baa00"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "0f2b6d3e1f71c37e79159ec82996c1645d9953d8348980a5c29cee8d64866156"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "8d5535e2bb5000f7a12f2adda2398310d7f91216ae41983ff50c46a213113569"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "46fa06df9dfdb2dfb100eb62a6e18cbb333fedbc574ef24a1d2be7c3da4e62b4"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "a4fca5857e2698d08ac98df807af9ee4b7b01cf441368cc535a807e46e1d1737"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "01ef4842cfe0bd83499bc7d867ca1a28476ab89b92174722d93c519ace5d8e05"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "161001d374ef48dbcae38bc84193e999262efd969ff7518a2c9a60b5dc60d9fe"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "27a33a88b84bb0f4b363ba9b124e51e8f8ad598f58838f7b87ea18d97300f0ed"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "5910b24dd86b2a1a3bdb61dfb5e87f3a9398c2f1cab0c4319779d2051c1d419b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "7c0be7b735e75eb5be868ca91893ae0d27ddd7b6b6f41ee89ccb6c47ac8ee907"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b663e078f304c55f8a6fcf2635a49970c786e717aac29614c6287ebaf498492b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "cddf7d064b97cb7f2e26d282a24a01c900f0f8cc4a86c600dd79375ae2dac428"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "692f70d2fa7ac90a57b1a404dc41f93f65ef688d912c998b8f656466695d972e"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "d9ed6937a338343d6057433116c2ca74d7021eed7cbfc6b475a31758cec28314"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "a24ef4a6ab2db6519990eb77f6a16f3c372006bb3c29613f768957a40b3a2e09"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "c304495ca3bd3ba0bfaf07dadf732f7e93aca4e21ed857b36feacc818e120841"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "d2c4a8df8130e7859b159c0ee31902e7af2c72b25e362ee3011b5873e65b2cb4"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "3ab2206ea3068f3dedca89173e25447e3ac54065b5fa4472b9ac5f953f0bc813"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "461bb94a5ddfbc8b804ab1fe4a79f850d3d860f0ca3f115d40e3c7089da73090"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "21df88bc38a521c59b3f1b901cc34c62eb49ccc0255d6927b506a06fff55c3be"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "30a1d17ceafcd760fe4e7b3956de256cbc29b6df5ad613d53ca7248f6dbff9a7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "9f129e67dad66c03301858efbd1257391b33a556fb7b2c346053cf531e2bfebf"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "78b2347c54edee4295c1f89e4aa6c57fa9b9ec75ead1c4568ced90416f903d76"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "a6e65a6320c2290556b25034f9549d6a350b5168b03c56353c07832be90d5a54"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "0ba08255d33e95b68e273ed53024c61bebd1983e67ad563cbb9b245d0698c7c2"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "aea6a128b6fe463be451b6895808f3ce528ec46f4c864fd341ccaa65f954fac8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "371417ef66b28bea266297bc49fabe41d8e39b0f4a4866d210daa52ebed9e78a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "c30294b6823b593fdac34a4cd056c32bf385944b894fd52bf246a57c584ec48a"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "f430d4017b29e1449eeff02ff98e7a0d2e1e7549920f536189a2348ae613708d"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4d35a552cd1ea5cad4f99033323671e67ce456f7e615202beec3657e49273311"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "ad101d74ad0820f15866afb643e242a122cc37a913a10a44365e381452837712"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "011518353f5c185a710bf0bb53ee5e2b811c6d1c684702efd2e8dc6c703b0848"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "935e2ba8b5914ec2bd3308fe60f3a4a70e514a060cf0ccbb8975faa114825e54"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "67e0e7509cde0b0b4b44add0566df855f8ca5c8da747f12811350e657261807e"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "b8d646646b61d2513afc4d5091c8f6fd93820849841d28907d73edacbd3b326c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "239337c1951dc94ff594a1c14cffdc3fa4bc57cef3e104c30ba5d37f6f76abac"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "01a372f7003dd57ffff234c24b5de0b873b7129decfd1dfb139de66b44f0f88c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "067daf949d898f4e2a9c6dbad3d20ed495afc99b70a5b02e768e624c89abb46e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "e166e638b25029ddf765111ab0fba789e082bce50e79a2b0ce974efe5d762d38"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "766fa1373e5f832b199c5e4400188e782f0ec003f181f2480ef679fd94409565"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "8e1e1c07162e65ca50128412725e5abe949316889617d3ad5ae972da914bd53f"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "f57417243dd37beb29d33914ccbf8471b03cf22334a8030bac686f00edbafcdf"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "7b8fd1c8dc9f78c60c9cc027546903b5dcdf4f354c9fcd828f6cbf29f1e8e95c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "f8a44b999faedb2c63cf511c17cd045da15b436bb1ce11219ab43df5b4117539"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "8b9752532b2896d0ad274bc20126cec6b7e33f5a1c799b2164bf1fa83717590b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "392b71664895e1e19c41bd0ecf9eb79080bf636e22b247cdfd90a26842d7c3c8"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "48d78f4c1b4e60f74d29c7e4c061c450ab588e4df7bfcb0e57cbd4b3b970390d"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
