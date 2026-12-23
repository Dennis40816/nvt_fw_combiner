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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "dd1ccb84a775ea15a38aa1190de24fbe2a2b5c6e7c835c44c0a3197bcba5e15a"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "4ab1196cb98a78118248cd8b3b3a139b31ef2418d4e9491b2873c5132ae8088c"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "9e05d7568a0882d12dd89ca18c61cb9a18d34a414def02ff7bef5e5a68d14403"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "8fcfd904c2454e5609e8765e030e940423b1564d6d075ae775dc7149340dd9df"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "51d5265dbfc91f332e09d31143b89e7345adab118355f9ee1abac1b38ea44287"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "947d5e75f5a8897ddd0f1ff574c478b091d94dd1f7d6efe674a778873f766fa4"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "6481d925112f77cce7449929c8e09c768269e7f0caa82fdb9a07b0bd2d410008"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e68e347899620fb911cf0124a842d58cbf28e6b3144f81db674898cf2e57cb92"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "827e9c666c9898db5ae6bdf1beaa40b1ff7ed13620c7eba763ffbf683d7dd53e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7a7e82165f4f3582d63356956919790345c0717d8689f527771fe9c4d0bd1ba1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "8004805d7097a7300e475420b3fbcc2673cdb0becb0e9b527935bc799f8780ac"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "5f258c133c1b74412f55c8270c2349abddc478d105b4989d9c752949693b146d"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "97dc5739d5cb6c30078d1ab602894d95dcb4b89614606e308c764c5021f9d38a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "d4daa344b8a8d6add8fadd5a9f3a9176c2177bb5a260d42d1026ae0fcc466a9c"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "f1fc98de756907efc98292849da9128acae371df31f1b9bd5539a7ddcf41ed4a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "750fa7ed9f655beb34e95cb0cdf17be630652fefcf1f7cac05f3464eb2251029"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "1422b5f0d13708b74b7e7d6e842d014739fb91df6a8f2454fa520d0ea841fbf5"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "b1946a8c43263688db853aeebace4f975a2f3ce3bdabe71d0884218cfc28b1fa"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5e7fccef00a7a524133c2c37425644887bebd21a33b91f23294b5a22f4a14f4e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9354ea72782ea07eeecda7934b9972ce1c542c7030664446d88820181f2947d1"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "9bd161f61e1187290925d29e55b8db26395bbaf6dc9063af46248e05faf9af15"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "3613cade6cbdda2212022221691150415c992f4971bee0d074695ea569906db7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "a8ac989d8b7e9074d8cc4b24f2840298769e495c3cf236409c2dd6ca2482bca2"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "02096a4119ea0633ed9a64b00af95355c908b2519b8f1b3d4178aee20605b4e9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "12c2c35d9bda1c4bc971d2a1f90ded39e12b38d04ad2f5be3dc052f7a24a7a30"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "d6f9831b5ab267e2b2a316779a277d683beaab2c0f83e6c14eb8cd0c924176db"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "d60c3bdfeab9a40163f70503da821fd936214a855b5ba822a60be567229d93e2"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "726a8d9546c0ab221dbd71bba0e92338f9b83f99676be95de69315ca119b3edc"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "268be320f56eff89a2e9a9e7c466b2244ea50a597934e66da13087fe87eb43db"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "83d46b7e6987bd2606382cf68c28a9d7bc0009959eada834636d59c22773842f"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "1e9e5cf6227cbeef413a94a5571068b2444c3107327747d6576b9e4fa48b07f4"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "ae000620cfed6d007fe64c52c444606cff911642b8f1aa3f8603b62afd5ba153"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "28976f6cd5c4bc8087a3d73adbf8831a208cf7e215d426f2362033bcfe300460"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "6c1af010070332ae6a61710ae64457a682f5c28174a888365d2bb967b9099c3d"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "36218bca6e930c225d734b5fc0c16d7bfd9fddac69e832ea98455e11b6cc8813"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "cd7d73d83a0635ec6b1c2d363f57146f06d3d4c3c692b60d53b9b8e9c34adbd5"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "464da01edb11168f704b40ac67b0120aa74eba056bdc294f626b05a38589468d"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "aa4b5ae4f604837223a5a7724d5aedf5382b3a8e87066330c617d023540fe514"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "a63fc4f977d0a6fff26de55f6ae82a9675f1e4fde0f298fd335d917bd0c3e54a"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "73ed5f707792ac95a520c39d6fba81a899b533ad0c5b077cc7787fc3b00bf4cd"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "bfa3923b481333ace3f5936d534e3e625c3b24752baa2c71f51c4f36cae8eaf3"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "003a52430febc672565619590a1f676a3b657bcb42c5c0eae53a5e2b0b763813"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "8721da1fbd55a229e743eefd0b8e1ca927d3265ef20b8e227601e78ed3bcae51"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "e8374ff4bfd6f0fe4183b75108d955bfa741c9849276794e33d07a0c9271a648"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "45f1c667d4c5c5bca743a9c7b3b9e5b826547beff020380bed7482219852315c"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "ca8cee041bbf9922f3f3f3113347f89b42b7a0680320e4f4f3b3c27419cb370b"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "9251f7f52a4f45447de1e686db3db758c1038881b35fd85926c988b177b46fc0"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "8b1bf2b466395de7c600adf98d39cadb4be6853903a6332c83e7436281ddaa97"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "5786cee49b3bb78b17666eb8f6007e5f9ec1bccb0253e4f9d0ed609549d9694b"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "be36195ad949b8a2c81b420265942c97bcb17f657fae478e4a349ca572099956"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "9088a3cf42e1472f6485679e230b5adecb2f02ac2b37b2800d1636a9e2542b40"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "62e1d9a45242d5408fd023d13d7ffc71f02eb019b17bb0ac3e1a5757513b26fc"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "1114fd516a3321698d9739f353b98d127a03b07466190f5cc4ffb0604b918689"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "a584a13f0f624c67552f8c9633d4721f2ea10d96343c98dac4051d83dff2ad0a"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4aa673c581911b0768ee7ee2869367ecb6100525a539fca35cea288f3e805670"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "95cb214d2ae34b602950d164dda7c7ff23261e91b3ceb2b666eb13a938cd5d27"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "b2481e241ff776febd6b691773f7dd19e7a70426ecfcc4423984da27d195fa8a"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "e1dbf5cfcd4cae978f4a9fef698a172523b38ccb85903908f11b8d4867d24da5"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "169749ed6225fb3f4c8b45ee269a47e55b9f4da56898cb3372992745c6e853ed"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "be6cbf5f195f5d45bc0b071f5d34eac0d30cc62bc4345ce1550808890bad9354"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "04f9b8bee0025dd0306c873f091b82dd14a486cb700c7331662a2db26bfb31f1"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "88b339aa110598cca601cc748f659d36ede4756015f31c94b8b8d5b29bc30e2e"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "c3c63e145436d5c3fd8aa9d742910aca7427d5bdff1be98306f2343aa5e70cd3"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "0d7885399f7f286c474bd61aee1a14935aa9a31758684473d942e5c87abc9875"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "ff95fedb3fc7c8a1c5e60cc464f32b32bbff532a760c888a1f4aea0e36dca757"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "7a5914234636a9a1c19f3aa34a684d0dc9fc14afdfb8d2dc5d4004de4e3585b0"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4996dad4dad6c1959e53bc1b6cb452075b7d05044d09639f9cebe3e8665f2616"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "3f8b37dff638a9fdbc0709fdc9ad09a8dd9f061562ac43d4b315e057c2fde3b0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "f66efee7015e032bf1895afec52fa73515f482e2f5edfb5aaef6d077d5bab4cb"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "4d8cac80dc0a032869a3b0ced8211deccaa6e7e3893d879cd4a178b16e674141"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "a9bdd374c226db99a974757432f8885048a757331605373a1d3c7ab3e8935eaf"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "a7e526ee2a27b6c0a6383e06c3e18662dca09af930e031105767201ae7ac613c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "2582e6615739c3588ffe2a52cd9e20feceaa254da3021af0bc51f062903dabae"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "3472e4948ae3eb83d1f1e99d83c9bc46f10d4f421d4ac841ebc3cdd08b0f6a0f"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "7441f55885e11934101dc095216ef86ae6b784728aa4553cfc3d5f2ac7fc8638"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "07689a1e73c917d69f8e5f2e11afd05a210828d7d60dd06b64dd4854b9e33d10"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "08c8551a5c7a1680f0861a8087617ae6ddf903b7062bba16886ce60771b83a54"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a9a258ae0da120d18425dec8e1e8520627d6da1875817ef5a81780351ccca0c3"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "bf0eb920a4772da980769551bda871f98c5ec6f0af5eaa8c137a6a0a6a9ce9ef"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "7e103118e9ae304ea68ae131828b83c4293e8008bce4cce1dd03107ff88f3ce3"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "ef6e24d93f6b346618ce29949da2ab591ae1d435512807f38bacb2cf987d7086"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "fc5d6df56be41c14d73b7a4c59ab7425c4102b0fe5d38e9376e4eb007ee05f76"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "6ec8b9e3be60391aabbbaa944a4995bd5c096fa6b407a654465b3df5250dab89"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
