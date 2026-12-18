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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "5214b192336fd2b7e64593dc05cded4990912146941c3bf54f88791f0f0c2a27"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "308004aa57091d5b38f64e420f70d562a451c13410c19c1690dea7966d0a5268"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "0c725e17032a742e6a7ca02e5095e0385eb075205ade9e3aa11e48c50c01b52b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "64659e4c47540c579e44a752aa151401366293c14e141936e584687e9bce50c8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "327a55acb3d007a99551a6c458cad58530c98d8aed73572a5d4e9f522f305302"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "cc3b60c841fa34aa17e632585d5ddcc0f2a618e8cf2a47f313a47d5a489c7728"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "800c83210c2af1ee47f937ed1d0b59e37f272e60a60db53f60f2b28a543dc80a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e440787856d9800e69299606406709a1b272063ddfdfcc8367890eeccd235a9a"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ebafb88b79bfbc20371f7020419d4c893905c17f370a28929430bd9f304c16e6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7e6644d889ac2157ba4f1087415603262c1c978003626fae4286494ec7ce99c3"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "8585d2f4dbb03814d1b418e3fc48915df1e2fd39141e32bd81e4c792b08ee68d"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "9b41fa242d15dfde6aa0783bcbc42c3a9f934e426bbb8c9b5bfc12353c56d56a"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9e5eb5473648127cbe4a3e24b93fea3336885d7ab39859008ba977104165c688"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "a9870e2a77494306d6f3974f9dd9784ed24b996430746d2cf9fa3ccd8495a3f3"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "e372b03c19fa301b5790e1d5cbde4a9b82790a246b54dae2cf8593d6f0ad27c9"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "94abaec7e47f8cc6408302aed5923d6b01a86f69f3201b6f4d5e65836c8cb244"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "feb4af7b6cebc8c8ec514196f83df8d75eb8edde4b20f761e0356dea927405c7"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f762398b4db7c65327b237d1b1e5de975d1dc37106b961591027f558fa7f0de4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6e398320062c74eedf04bc33ae26f3a26bff4a630b48a6a547ab92d44da90336"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "f09dcf076d677205c87b96a6e265f55676cfc5cedd747e00b2b87d3010db930a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "2240438fdaeb7f217fbc85f5322e9ff70b78998f1c1843fcc76abd9533c6eaa7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "caa1c69cc3650e128aae5e33b8543386cc7a57f2cbb2d6330c4cb2bb5c796b8d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "c0db364cd519a251886a91d9a31138cb660a4da94e3e85fc5bd7ac809d74ced9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "39172cbb36e8cb3b874c5b55d7e7081c78b001dcc95b67f24185819cdb517b49"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "729a3203191e832ce590bce6787b041b23853c49edda66d24506c2e2765f53e9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "28c71e83c4f537e52f216889b5bae42300a162cbe148a6aac6f54eae2941f501"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "ae54942d8d06c59df55d44ee326ff4f81923ce14d0262122861ae3f4d8f262db"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "18a043ae31cd382e401b178c2ee17eb3fab560ca07f6c262f08dfa292b992223"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "4f0c89d52ec4cde30f8d4a5fcebed41ee2d6369dc91bb0475dc8980e9da2fbde"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "3a6b5ca77e7156dc3d7c3a20fb6d0e93a22d3030458462a229722b9089c12fb5"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "be615c3d3ccdccb9d3713dff370e067d2d7187acac7aab639795869329cd89a2"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "a189a46d75ac402fe6f1acb54f2ac811eab24c2a6633d38e91c21f6f11646596"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "90b8de9d56a9cc893cb1332078d95b4706bf1a3e86514967d3107e3a62d96d94"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5b809ad213c10ecd48829809fe8b78544aba347787573149832ccdab1240c3ff"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "82725d4aa6f232d0fce0af7e29706ad1fe87eef756b6a5f2b07dfea1a96d37d9"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "45c0a1e5b0972e303e4bfe7f7dea67d3ba85850eff259675df594ec786cafc47"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "69b74dc96bb178bc36adfa2184312bfc97d5ab8ac96a75521a37b4dfcce7082b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "e1432fabb90b08746bb50b4e9082081eabd0d9ffed50d5347e14dcadc4fd67c2"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "42625dd2c455f297ba5fac620df1233dba35138cffc0198bab6949793b028497"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "bce445546646a5d116416a71516fdaafc2167cecab392e64857407018d6e6d99"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "e57f3d9eff02a7563c8e6c6e0dc8d4622aed82d72e04d00f9525c7887ff4ac9c"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "d865624451d804a57bc8fcf4b7c9c5c77b0edb8bd1df2640d23d0b5409db0294"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "3cbd42bce293a44681fa55f8a8dac564713cbe843aa6419509b0da6378d04142"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "cf1c437e5702466d8e2fc53d7a59ea6764084d61cc05538ef407d3a4f1599722"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f7bef50f14461c8dccffbba228e9a67c45479298e50d972c72e9887887277483"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "262acc57f57a3c9428889c8772d271cc0366f166fa7ba767c7c4e1142af0efae"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "b09b598d9b9f6d1e400da851d7d27194c22286574f87fc202e08bc6b396c831c"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "4a2952f158a227d7a3a2d759c514ff89e42940c6105b2ff4edbfbe487b80ae24"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "1b97a6a9098875c4812e04c7289fbce3f27fffa4aeb61203011f87ddd40feea1"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "d71a6c365e407f85d23fecb95a7f5c33aaa209aa199088c9921db4ed5148be28"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "08b85937f37f2648b8d12dc52d9595fa5bb8a4c9c96f23227ed661c2979ff3df"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "c5d32d25c283663a8b075ec17632e172efc1d90434638176caf8abac9683d122"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "9a194a8174304f132383625ff4e75bc6ec395c0186384cd922728cbb188b618d"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "8639c12d511849bd9bb0c37b81f8591c68f88b37597b2b4eae981b295c52c950"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4a27bc4834e817cc0c0c3d6b600f1e32bc66f208564fe6774ad4165c027be947"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ae86578699f386fc5af4194e891b533a65ed30e99799e264fe0b3e38c3e79185"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "25c327705be26d089243562827e33c2a1c4b8842186917f133b80494f6365de0"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "64bde7a3ded67a69d650e14cc5781d241d752338fab9225ca993e307db23af30"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "cc4c802ebcacf92e23eee3887763921b51fbc909def1d8b69ca5cad1ad238983"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "6ff0c3e078f297100ab3d7a831cfefd0cfc4eca8b297cbdb08b56449630394b5"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "93f6cd506d5d987f0234a100ff2108443a141e998b85ac07674064a8829e12f4"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "c91ddf8bcc741dfefd23f358de99aa9991a220271267e596c1837608844497a0"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "30bf5f3ab58f3cb5aa4d704a41a363af4304d59a9040bf0492a39f01a951a52e"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9eb76aab60b0f309e2d95eab48e6f4ed406016e1bad3fd5c8ce05a84af280cb3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "1efc35c0515210ee54040178e919f498875b6d1940424bd7d38bdee6785e0cde"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "3fc0bedf816a47fcde746b62263025473afdb88fc2d798ba29f9aca8da5a1eea"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "57a424688a69d04834e65c5194fbc7b16b24108a1ad270a39b529e90d35bbcbb"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "26ee240d5833c5caadfa951c321ec15356db3d32bc3bf6d2994fce754fdfd5da"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "bf17cd36e5c9159aeaa4f543f51a116267b6bb1961f41b4d98c72f0b89293cb3"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "de84cfc5e10b95975d63c9b68040e96c351794b1943740d28a06d18e61cd0fcf"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "c81e4261a594084f5e9f53de9f907472691b86e3b98e4590a080a6577b743869"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "db273bfc941a0ebab3790c8a8b4f35c7bc684474301007e4b986d7a94e35474c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "d42f7e5100bbba659c54cfd47c18c6fd66273e2cec2f405fc6ad094678113632"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "ed51fff19e38a7796bcda8a5b51131f2f6e0e642354227944a10a00281acd8ed"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "91077115538ae9661af9434a1385c04396c5546c0aa297cd7c08825940f61c6f"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "703633783094ea99f464908af20b249c52c83b6c44a3224b66fd4f46a35da1a6"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "2630e4687e4e7e12cfeb3ca77ac228d4646971f56a0eb1a1f98084ddabae1d07"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "963303a83558fcb8685d2cc5ea76e6c81b00b4fe501b4e2d9ef0d6644746a603"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "8fdf9c1c1649be2db52287da5e1e73c74362a830718cdd68871396650e1696e2"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "dc3589f9b5ca5f308fa210c7986e4fbf58cc8be314be6e7220f32c4707001eb7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "f4d378b84802e4aa5ee5eb1bea08b6f3cbcb88a88232884c2ead09a751ebedf9"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "29663c74f6a44b2e27b01c29b6837ab57efb78653206cadf62c179a87e20657b"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "b439b82298dee7d5669b157be81bf1432a649992534241a8b5980831e6c7ab13"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
