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
/// 2026-12-22: NT51951 AB/Standard LDC declarations rebind the merged tree identities.
/// 2026-12-24: the NT51919/29/32 family is built from the target files; the tree identity changes.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "586e769f1f1245359f999ee433ac4fe2e430032e65aa58b5f1fa679b92b80af0"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "490dda5cf8381561344f0d034f7f5cc40cf0e4f7f157d13c2e40b2176f9f7ebf"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "7ffc257975ff21f410b2ea17d933037254082decb2bf0fcf527a4008aab0ee6f"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "e115d0473780846d8513f57fd49cc69119b4b44f53ca255b4364b479038168ac"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "233ca21a19984bc084b543bbae09593831a8664a0135b8b21414b7cca2299239"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "827eae0cbd27cce2593f1d698264bee6bf3b066ba5cbc1b1be5a3028bfaaa11d"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "f1ccda8989a5343227b9c042ee77e6600cefae73e4e057183c198723bbe90d5b"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "a9bcddc6df50ca0a07f081e1734d2e0e8f4f8e045cf291d9dff0f5aec7db2747"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "f658260634a090319a6add0afa6126047a2bb717f58cd0c72fd4f13dd2d80ac7"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ead7289bb91dc35eaaf9261934c56cfe6d23d4b87b208cde10d19098f459dbff"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "01d46df77a59befe99599b7a30699af096692cc8684f8db7cd0dc37e0e19bba4"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "2f18b846e5325b66f8202705c2ab277f73cc94b9e5b680ba1e359e46fd6a87e4"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "abbd94d55e7398421bfa7ba168128096f03f3ced13be3aff35ba9b16648d9e97"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "624e4adf1a14328817475243d032f51c3040e3b32ef7d95d2b9c8bac3d528605"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "6e54eaec68790c694ac4585d1457a2579f20b69f8f0e0e1e26be4679f68e82af"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "7199a37cb8460ce4050c5d201a88b4045f8d2cea36dbc722c6f49d1b69328466"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "90077a6e1620acfc24f21bbfa12310aecae58da53445ad31e04436b467ee9fe9"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "c10b269ffb342110863071807f9c4442c8e948ace8b9f986ef0ceba1ec2648c4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "f75cfc4aa1c177f8d006063006ba48312c1c81a9a9b5c21c287024e74add0cd5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "6e7137cd17c3b98cb91820f1ce75927946a074e0908eec3610ceac657d7b9e43"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "0177e62096adad497baddc6c8452eac456b55a14908de464ca775dc32a93631a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "fc7fafcd1640bdd6e887a53f6934c6eca0b8cb4caf56ce58d7ed4f9c39aabad5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "c825a713a9a0968ad202d8e6e263f46388efbb85dee2aad5ee9b60b4b41b5c6f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "600623bcae82745db7e129115bb9eaad5a247c0d1d7600ef19702803c815db4a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "20d4702e55d6b8156c7c12a92b1f4ca7646c1d7beb928c9206108cb842f4c295"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "ca7858e8cbafa1a7101a4e0e63df977f2105080f6c08aa7c7c92915992df61d3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "85e0e997101afb96c9286d8177420f8ede28a985b218808ac024437287375604"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "50dfae137803524e22d8176715ffb8941de944a5a0339dbe3a9557216e044462"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "abbf005ce2d33dc6971a3534cfca011d8ece1fd9504ceaac39ebaada2264d31f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "cbda66345d9c80a4df1e215e5b8fafeea3a1d87da062587c181959e36e59b03b"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "dc911cd4e5634715bfacf6ec437fcae491789c3dca1b1b945843725d1d01bacd"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "2b48c2688447fb2c42db8741ce2ba9c3a8abd843e0400be30d65ee7d118850b6"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "aee3dc01b705d6f78c792c0f2754edf560c0592417ba5acc6899e557da894243"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "4a25f1b8e260f4fe23414700f29e0cd95f3f13d9688c137e7010d6184fe30ec5"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "800c114c582ccc496bbf07af95e91728af66d4641c1a8ddd8df5a0b2741a7c73"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "ed896feb40ec0ea5ff463007dda5a44f23af0821be44f493313ed21790823a37"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "b2ea5d948ec8199b62c42bd00fbf06c09e148c76150e520626d6646b9139dd98"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "89671ff893129b3ff7b4c9d4f27f138627988687ef455c5d9481b49bfccca73a"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "f8bf02c91c71178bcfa84c2a64bf562a3f86b82e69cf18a47c4ae232fde4f4da"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "efeb51453aadd1a15bf0b23286c7af16223d026372169d285e3453fe72f3e156"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e6a33da28c328eb9ff9a4100d1f1d127d4b2afc8d874f7137dc650f9fb3344b9"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "e9dd0afdedb2244c1099d88af4f1cf8bba56a11e9bbbd24a4688a69824090cbf"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "0a6dbd9cf6e876809c4746638f332db8018682f1c89b42b2e94981de57c4b6b0"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "44e9fa9ea8eef254344e240ec70da03d3511d4903820075c26cbb555c10a33dd"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "07bf0cec57f148f697e6db580e18e62eeb48dd541004a59598db96290e50da02"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "6820bc25f6beda7deb3f286469f052d031cc8aad80563355d652a898ab051414"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "a1e06a100906dc5c9c13694d1079b8067b946442e63519d379d35f5fa95c5326"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ddd320205c3590133924de82d442b135db70e3383956c295cfa8ac8f7267a23a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "c5baf9e43d4b4a0526b3b7049c2f8a6eee0ac1cd96e786c71e2633acfe29c00b"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "fbbe82e7c7617b23f7112b160bcae02cdde55f14403333d610d0a962a1d17e13"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "149ccd73cc21a58ac0dff8a84884fb14e47c3091f1f15a3e12a7b8f67c14873e"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "3624d11756f9a9d82e78d4f912c4d371bb56931114a2641f6756602cbb46c8cf"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "7fcfb826c3f8629a8d25ab47761f181a1af7b473556ab985a16368302c889380"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "8b4f643d05a45d10df6d6b53644f488218423bc066b00079fa92b45c2407d6ed"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "6f6ce943da55f64e9dbafa1de0fda89ab72d82a4c3ff603757615227204f750b"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "747b0251cd3691266b356cdd0b7d463ca52ce206062cdf4216fdf4c3bab0f66e"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "c535aee0022bb7ffdcd13ff8217acedb07ca10c54fa38f3297ea7abc0be945ac"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "83bb785a3836bd5469fb7bee90b6b796f75997753bda5fd1dd81cbb6046b0ad2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "dbb0cca22b2aa24116fec9dabd140542a7cf8137adf1c94ce22cd0cfd111d333"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "af3883cf32563aa093c58605eb1cca84296919f86832258d936c361cfb7e9b53"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "c580eb6b1d1505bf823977590d8971fcdae69a048089a357b0288f04c76b4cc3"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "516e5386f4e72f6525f40ed218e05bb5821e77cfb45323c559871e86ca45fe0d"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "29ed344fb7e178916a12444c37cb90904c09b4fc7d6ff856c4d95284414f0ca5"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "0983cb49aff9b420bf56096cbdcef59c84fdb15689c9177ae27912dd25986269"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "6932c61f14505d13c9ee39523db53c168348af4629c39936888d5966e488e22f"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7c6ba733c301d7274baee6a49302a31bfc3ba92f28478a9b1f22d072fd20201a"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "8cbdc4796daf0e213247b4919b13c9afb712d4e2bb439998e18121c25c1caea6"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "638a615db2f404edbbe15be48875792acde149d4b8aec7212cc25de36a78dbab"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "8ca6336229480b83c8f4191f0a3505212fba725c180cdad34e51f8a0efd95341"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "c94026dca57febb39d45e34e6ac2288315c710a6bdcd8ab828b1dcad1a0613c2"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "080846316ef892d4564b6a81d5955604cef3c38d43b72b7ed67f567bec685515"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "59bfdd0788a5b8cc5064464cc35afe16e9b6a2ffb6cc9e12273fa1413d20a161"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "82f147f80c7a8be5e6dc2121edd436fa330547f3348bf4cee1f60a9f4f240d86"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "e9035219e6b549179f6dd631ade87cd287c21cc7babfd793a7a438a7b79e154c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "9a0350d2511c6ae13f6e8b58873e2547e8e330e34c624518a4826d33815d8def"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "75e23e37fd2a2ccd8e93de20b2bce3878faf10f5fee6508bc3cb29856c57ec3a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "2388c596727873c56c834116698acb95b901ddcbb99b95f4999a51d54d04d33d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "89fb9af1117ab0578603723a04c4c47880700935ba517b93ff5e487ecbca0fcf"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "c039fbb20530937e65ca11cb3ccf98a72b4119197b3b98ae26ec274bfbc8f438"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "e7d5e8cdcf96c11d91ca6d3a3bd7e00ae5c331fe5318a0518354c1781638d3b2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "3a760a50960799799b99f78a43de436bc9ef318eaa36b9f85a0824a6182c4b5f"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "9ce618230399701583f2391f5e42bfc75231f4c741c077a42fde6de73b096eac"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "494f5346329848f2f094e1963b35b8f97c8c4ba8431854b0318060078f7c81d1"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
