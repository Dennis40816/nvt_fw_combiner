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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "0d254ae7d0b957699645d8fbb726c0cd71f5172c0acce5b2e37596b790cd5570"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "0acbfbe18fd8f8f860d677229c3cb6f112f0677d6d206cfcfd344e0590a4a2d0"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "e12c36d251291acb745cbbd8e39b3d97ffb20d80a41a3971c25270312a5c92d5"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "61983d3a20e8d5a2525396d8f8a5f153d5474d579aed35e3d15a5934f5c4489c"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "e0db62962accb0a97ad75de528a44335537b561e69832aa4073662551b98cf39"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "1f9586a1f2331058aa2ffd8febaec716af351c35cb80af0d12a6b41a4fded811"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "bb86b09da279d45b5afe5d622d06d5dea8a6ae1902ed8520399405205492e63a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "226cd797009f2e6f6c1dbcb2039cf204a8114f7c816d6564a69598ef0972b2b8"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "033c9632b7c0708ccd4ac123d76fc11a3d03b36c86db9f3433bffd6a58746128"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f1b5b0ccc399437952a9ba9f5f25c7af96fc6ddbe4076e73e6f1d71718fd248f"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "9248dab6dff4adf1e6928f7dd013ceb2542065fcd34c5ee3525cce8e27c22fd5"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "a23b2b3ce4bcb85e2c186aee174909a37e9b0cbf597584a9d86b89055171f543"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "11afdbad0e97fb96901e47c95f3b3d6371b6ccc9f1e3f93b8f2c5f404a96b2d9"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "176b7fce8094439c5dafe716bc6b25fa2f4bcfe68f1add39c30d18ab5735d302"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "04f1d8660da06c6fb068f6cc22fd954849f87696f2100cd91c5ab56eee768eaa"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "9dd3b2b767df8329c5ec10729738099bcd7a227a3464ffe1b16b85f570029365"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "033f744029fe8b4f46d7fbcf7e6dd2b3f51ecb29c5cc2a3d72825ab635490448"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "b63571575a94b2d7fe5e6c08523c4f332bc006e3e9543c33ba603b68480d9b73"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "32107f0fbfc7a5d0ca20cbed0846008fd4950611193e22b1e44c9f379d93723b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "30a58012be34ee9d9a0c7ba9d6e7611ee4afa0311ec70acbf0b20b8175b4640b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "b866646c590c76545ca35666088146f82cf91be7805048f530416d5da075314f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a31a132a2d5c1d498af0397d72d197ebe42c8c1d59a85a03dd56b1ec1cf6116b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6fe7e3dff944cc96fe532a0cb17b8b24cf1e2b470d62e92a3645a28a6fee549f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "2920e014a78b94f042622cfa35e566053523fe2c2a1150f2189dc0e8724a2e95"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "69a82272efccf4d18810da94ccd147ec22fe680195bccadb71b71316634425d0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0b357408cc156a4c56c6acc8fe0293f29317c0c62a759d3d8076c235ee781d11"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a497ba052b65f753953fa3f628f8f23a22e60a36ace50af3c56db6110c05ce2b"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "cb6293b15483427f8741398fa674a3f9f1c9f2dd5392cea2fd82710fc482af69"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c7824fa7ad4fe995615644554e26bac5fb79f4968e434896bd748f757ece8470"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "dd1c6ca8f55370c3e6fe869926918c3c8f431f7bcc7ff7bf1dc7bd1786a7d2da"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "3090ff66c10b322aa76cad5cc49cf9abe3674acec6977e71c1ad200554e7ab18"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "874fac9287416f9aa0f35d92bcb575241f79d77eaefd18a1954d5d4f42d2770a"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "00bfc0f2b3a4f43cab7d690fa192f87e0cc5178bd568caaebd9d3210f3e1ec76"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "61ff1e574c7686d4d643b573e7af6d1da3e378e525b374487a037a3b8bc8a116"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "2f14c398999cbca0d8f52f94ad819663de23ee71e3d90a70172db38469f626fb"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "b6a036c7b118e90103b6d32c5b508e5c2a855c300150b1cdcab1e532d787c525"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "c9624b97b3b627acca33180a2f8c5b2ee1a92b58d92f0781703931b7b647b267"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "cbb5685c096e8666f9587ee6eae5804bc0340f6a0288600196adb6a697c4e469"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "cccaf6f911b3c5126a1296765eb51dee7992b8d3f94384a8ae922a69c754fe07"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "3fdc32507c528acc4a22b601442d104e363e887fa654e4a069c414bdf5750f40"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "8394705766d73556447bc45c2fe968181829fe15aeb5cbde7c0b56df6a2682c6"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "1fbf05ecb4e2a5ac52dcdd72bc383a092a145f401d2360b4ba243b87a842d5f9"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "a11398516a0e1f1986d78e27bb4d1c947e39bafed6a5cf924b0e8229e96dbaad"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "03778820120645beb701e8c06d0416b02ecce755bbc516883d6625946f7dd786"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "b47aabbeba08a82a92f78a27668942e0ba85900a482273f6a5065e58da36f66d"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "8287188ca43e91087c732413139fd95270d09e5fec47bd1e4f60076704c5724f"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "cc18e25ed3d1ab2e42a249a938f226c2cd793eacc1603ebe60985de8e9927347"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2354be352d248fa14713529b6a85bc61fbc4ad545898b1adb820bcf01e2db171"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "a590e9437ca8382afc6d87bdebfdc629061113ea3bde9ab2322508b18f525d48"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "85ea21b2e94a506131fed9ec9b9a7bb3969aa5f0e517976a4fbe87c44f9a1fd5"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7a20eb28fb8d8e6998e3a1ed81077cbfb9bcef8f50ca0627efbfb775e9705c8c"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "0df1e9805895a5e4fe46f0fe96245e073a3b7419b3ddd63723797fed5285c3aa"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "0f26313fe361fc67f12b8522886c8491b31394f83d4728752b609eedebf89ef4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "2c4ddb6fb2e3124693a0df20fc5577f4ff208c1a52ac08405968ee9104192d5a"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "757c78cb2427801dc791585a06a52dfd5bb5b5c684d937593e349956cb5c619a"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "b15a02ac56f23cb7993b8dc7fbbec16c4ac031f0697d6cccb227acdaa5795703"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "cf92e16ac8d0dc7ed9352a42bcf6e2a56954d68027017c827db70e228a672f72"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "865b2ca1078aede0aba334c1ce75067e144967a0c5be1967cf73789fc640f52c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "2c3e7cee23be5fae8d81d6baa31bcf417181e336094b90ca20f5d226094456d3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "b4788e60601e7f74c6fda13c895f39d0c1d3d57b39260e492b2b291da54d8816"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "ab80d8c289169876a64d5e69e4437717e366c885890deb611026cdac72d28b9b"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "fe179511ee7b4ed3d60eb0756d58525fd26bf56201bc4640626a242cea699a7d"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "a76a0bbb5d31382c23692a1552e573802a41d31bb1dc6be78ebed22f32806411"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "d7206dd63360c44e6ed6b2e2d460ecaf7d37619b9e44e8523f3197e715be111c"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "4f18d61f26cc9d236662091b74a814474d0517ff675526fe4ec62ac98d3cefd0"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "04f847a3aba77609da594360f0c3a1980fe9d519ab4802332cf9f7c3bae3bc94"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "8d21ff58e4df9244d4ee9dc4bf3cf680455251b833097d22f7da8d6320df5d44"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "5cb0accac247bfc49c43942c92831a2f25b63bab11e07ddeec51948e8fe34609"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "56502193c363c66e485e0dd660c6817704b01826f3f66daa99aeb935b592bc40"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "ab7637277559689df7e933667f878027175b47d6f0d382622127cbc6bef99eb3"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "5987e8b5e9bba4c2eb3b964a1247f3e5d10cf5e1aecf32e715bbe4a3db4d7104"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "474fbb41553f70ac30b7f0705bef5012f3b8e94efaff929d9e1c7c74d338c2fa"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "0477a52eafc6c6af0f5fa1a2424da41881af7958f7aab4c82129e48c4d29468b"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "7bc33ff66957a8444ef95acc59177b4a10a1eaec9e44ef9ad40cac7cef63c8df"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "c90d56f7f37e0b70bf540a751a593b81c06308cfed58df206a3da09f93b425cf"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "9905184744d07eaa285505b41b48a20fdaf9a32b8e1a7c20bd3fe351a5ada41d"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "28d3a6e25a79425baf6f6595b50d63284c3152f36a6a965e6adc1f757413916b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "a3b8380d8dc198580f8b5e3332951d6483ab148347f6b63e30d256c73dfd55b9"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "64c31f91764bb7a42d62ffba8b83a110b516ec386cc9bbfd777004fde7c4cfa9"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "c1e1501b1e6350c63183e3da481b02865ce5f9a42d22f1f3b5ae92b5c8bef6fe"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "3f88a5ba0759b87989a2884fd38f83be752c4d65bb17c53c5ef7b2f8126c4d27"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "1ee01c7a0fbaebce758c2a76be45062cc74b3dbd60e16e43bb1106b8ce37928d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "cb10ad55c06023c99ca71ad66c1020a878587a5b50c81d0deef79365bf6c86e6"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "579ba7719ff2f794b257b656a49291c00a2923b4344d7dcd8e7ca37656b637e4"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
