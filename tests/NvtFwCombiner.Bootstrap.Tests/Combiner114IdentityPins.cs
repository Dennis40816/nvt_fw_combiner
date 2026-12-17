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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8b1643d5ad496e11aee859bba85886659aaab46932d37b27be7112251f5838b2"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "01d3c19746b12d045347266c35b5fb6e988080bfc19b1a6f0e10becc96a6ecc1"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "c372c62a9277817d1547dde3c33377c5bc4a11e2d3ab258c3a0db65c6e267548"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "c6bbae013b05191dfcb1eceb1ab88575c41758f913e89b725ea956b3e104f7d8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "adfc90b77dcc20007fcbaa3ac33677957ebd41b67a4fbf56f1653c933a331d01"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b1d90b511717e74c9fbe396d624edd173ffb8a82fd360c26e17c2efa26fd0e3f"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "3fc1d2e3eaab2354197b11e11f6062ebf5ce5b4001bdc93ee7f71c897df63caf"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "f20bd6a0ef5e6ccae5c3a88ebb6242597ee12a482acfa97b5db93a5c38a9f188"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "a9ffaf2f28478c86049ec65d3fd95bf6e984115925516f111ed960860dd1e475"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "77df16b839e0b4f6c5559ce6c2abd7257a588bc0de3a4780c722248f76130991"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "d4a0de25007b59a504833551aa1be0249e0f49faa8d429024487fd53fa05caf0"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "8c627c9066ff8405adcbac49c3c598e4f1e44dda6ba85ce680a528a4652e24db"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "3191ec4e50a21ecee6213cf2f1688e6b8f975d6f88574f819517188ca5dbc075"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "6e63f23b823c4212b860431f65a338f798be1db2274c772a16292974925dc2e3"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "675649cb195f3022f0aa359d836c9f3b7951bc4dcc7942c8833c547967a2dadb"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "677436b5258a5a94333c418a58ee45701f9834c1650eb1253fb8162127c61c67"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "a13e15f7b08bc8b8cf45ae8711ca792c779adaa4a25847e092ae7891513c4f15"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "8195fbb30ad75659263969592c0083634ec283a723c895ed675e8d26c1223cfb"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "8966d5c1e4bbb4490af285b6ebe8ce0f50a86276946737fb4d7c03244db11d7e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "313d9e79ca5f1d2fd839e2a330db5d015a5ae1f9b2b687633ba1040f49aa4cc6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "ddd898d380f1785714e8c8706dfe2188cbe76c25e52ae4d7a19a80d3e4773497"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "b340ed060528c0ac122372f8e1c88c3e93edefda6136c898540d4ce7ebb70d6f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "1d34135bd0bd1ccdd7d575bd09e410b8d0d5b290cb79c82217b4f82ef2a49c19"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "7a31fe01fd9e4e40abfc7288a1162ce5745706fe42786583dc98b296c73c3ba7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "a90960567b1463f4f4f58c0144ab21079a77f1b480983634cb3324f20ff59256"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0df001fa52af655ea6204a341a7ea2d0bd3dbaf23a1bf52f7b7a1711e4c7e4c3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "44a73e6bb2b2a4f94e9085ceb565bcf7d8b777b6c7fd8ec5326ec45dbfc39352"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "520709c1a7170a4485c91e7af1cd8332733a03f1893502fb7871941f5cc8aeb0"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "7e43a26501a33efb5dfa5eb202059819b3286abbb5ca0366f4f88c38a9b38d1b"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "cb15758a1b38ec4ccc111a38fd3426063ca12e4c3ef281cbb1d405a259346d4f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "1cdc54b1805807f177bd5706b8baab0a41135662518957d87077846e34e7557d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "cb0d67f27c4e37cb68673b973eac574e7037ed642c48c60d99b9eb2d08c3256f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "595b7590223743442cd7d913ab86feda19f4c1fa6f63df7ee891d294f4ffbe9e"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "c1b01b7e1147121f3592df524347dfc067cdfbc32dba98e616b48fd6c7a98d83"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cc94cc4f15a96b917975b743c53c3e7b0873f4aab4722b2b9e7df599f8a97f4e"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "43288361eb55e4fd4a3a2698999d313d5e358c00010ce356e11e35ca155eeeb7"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "b3fd376e8e02925bc6c7bf8d990b0818f2ad3dbe8c3cdca0551862dc61963e34"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "f0db1db903671bcd2b542cb6868eb5f7dfde7128471faa5e876ee555b76630c0"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "065735f223273aaa328eb1a553d38dc999ae9eb1362e4629d1f01eaaf02b44b6"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "0ba37c205557498ae0a4b2b3d0a6ef7076f5f758dbd9e4ecb5c759f7b9496bf7"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "8c08d7ead6802217b91777959a0da8c8c51dc12a24bdf62b6b8e4f198d2f5482"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "c75002cd8b1b4bdc42dac79e001d27618d0d988525a1208dafadf6f2803ba0ea"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "ea648d94e2dac32a215c47ef596db101adc6c7cd5f1f2edf815e233ddb849b12"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "870b80c58d95de687bf8d547bdbcf74c0b5de20777e89be308d123d37aeef058"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "1d622e4e86cdee5058d8bb9d3ef9d0714ec0e35d0f0ec1e07543a837d569eb47"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "499caf0f17ef3a6c33d4ded483b4c09436b58eb1fa22a1941263116853fad433"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "21c5d341b006a33b5960294c10cb0929b521c71d7a4560d54d9c1173b1bf5db5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c8d1723121e80b8e9e39fe53db4d55638203250233ed1a8463bf4aa979e31ca9"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "07dfd090ee827f6c91ce59c4118fd949124c6b0497c2905ccf26da87c8c7545b"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "ce6576484a5dd215b976b5c699170fe9a6d54e4c1a14bca2ea9eeceee455d0e3"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a60be6cbf4e83603faec0edff6a5bf29ff6677ce372814ed484398d84e5c8738"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "5be3ddf9762050c09ea4ed8416ab673552cff64732a26470008309d36095ea26"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "57b5179cead9b069d1557022da92c6c5facfba54b0e2b5c992f862f2ef299cd2"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "79f9a8a8068782e4c017bcf842764e209c9b09bcf2aeb72b11e4a41b8ff0beda"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "3739b8c5d63a4b891b10cc82b8dace520a07df8c044968ca5681d73da72b09b2"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "f8723be7cbfd8dc6a58968d2c7fab0b8990e00f3b085bb3043a0b9a6a000e420"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "215d8a8b05c0428417c8e25f8aea8392c4e86be27c0579d3c4d6728c5b7a98cf"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "dcbcac07eed717b9e5cb1faba7711ed6299fd9ef3690b4d181739e915558a555"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "f3500fd75a4fca4bad96af72f52126f2e85dcbb36f800024d5d3b13dc82fbb1c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "a475e38ee844cc8b2542632b3abe5c23d9607cd761d0784de46e822217677026"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "f713f19f16a5b903115305225487bfba6f8d6421b76db74e355cf343040f03d0"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "3107a9b5a33e360021df2f851774488b1c7b673d38a59ce4622fc59562041903"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "a784eeccdf5954b66dff223dbaccd6c9733e40fa365a24641150a241049bcfa7"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "b7a327de6f2bcc20c47c0dfeaecc83f0f6b667249005c40ce72a570c266a33b0"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "46fdd3fd9a32edbceb1b137fbd30308c4fab4b2c7584b4c5292eed3c3a069b33"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "aa4f39f9f7d638b23c41b8490c69cbd4bcd39809f7a2996ea407cde148ddda3f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "c09bea4819d3de5c0f447bc517c951ad7c4eb475f4547f47b1b5482236a0efbe"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "e6107318ebcd84a42c8934f98d7c3a90109c0fc4a2e88c7653357ac6b74c5f3e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "4e2b3e2f9b28a87548679674cc2b267c2208f826e49ecb849c900887826219c9"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "980e6379acb2b6b589f8e2e29d4471da9fdfe9c5e8971f890de6796720afe489"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "9d4031e7bd67c7f83dd8e5719af2439e89396081a04c3b204c628e65ed008ea8"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "d091d5a743c2c5ba39ddfc86f5888cce7fcb7b9fe097bc1950fcfe729c3f0c94"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "ed1a6e5ca6263ebc0212178993e4f2aab213c2fa29ec557068568a17c9093739"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "1bf4fcac4edd889ec60e36d8666576e35da9576c1d75b36858ba3eb517965cad"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "6e30e7f707e2a099446a5d504322b708ab34712aa2820504be168cf9eb8f113e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "09f67accb28cd4cc28745ae9443c13ed6e92664cdef61bff9b0777d0ff6ee0f5"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "8e92abc112cfbb2a75aa74155d2e5d7a3f0f9a09a9df13c5390dde2e77af5f16"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "9bee2fcc04594a28df2cdd383506ae83a6454c28f1ce3afb7b51ff3e756cc706"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "76ceb9b9e8d6c141de4ec3b1884f709082599bf3a8398953bbbd693939be253a"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "1fb8ba2f5e684bf6567d8c84772edee08816da27001ff0d3717b527f6e4cdbb4"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "3a1a0be3f3498d3ba8c05f7caa5f29819b866b484002079ac13f3691e48dd385"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "5276d7867f920c1a2366e55f92d845316544474e77a21eb89b2ef436c131c851"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "2dd0e724ee9515b331b1641cdf9b7153b35eec781d3b59b1367737c19ee39ea2"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "e729c4f66252ce4860de32400ae61ef900b560265d30fad8848cc075898e37fd"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
