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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "3c30cef0bdf9a582808c63e42ed0b71c2c3f187eabf54ee088e674e933efd7da"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "f4f8d84dd7ae37b5f2b9979c6d5652e5764711e02d1799bdbe9d0135d7d9e0a5"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "69abdf667e0a03899f88c3e28d80ff1edc4159f2e5d6e02a0b52abea5b384c70"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "5b644ecefb5e6a8b4bc53aab7de53593cdf3b7130017dc57c3db477f87527b99"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "87a4471e6f81b3c38cb2a3d17ef4a59e60912cf9e9c97795a1cf17eb6e4f8879"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "f676977a9bc49dac5c6e91f5543806b23ac91ac0a93e8497035fb759647c8482"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "c5ba00de6e1540e56d6050d09198bf0fd6c73c9c5c704f854de040bdd7fb9660"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "13dfe6e604fc2e7078694a8cd77f2693005d420e9e7cbb500f1c218caebd7e66"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "b62ae2d6f74c04082c37cac36b969897f790d8f67270496a382e7b49019aa463"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "48b1e0c9bb9fbb03c836be476b56f7df42f9a3c6be2528519d1a648f8c7c7b28"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "5c335689b3c0219e2a10de8d21783a1ece75f91a525d2d00487820ece0a63657"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "2552747bc91500ccde9653563ad1cde4267c669da28ff6c3afb89148ab7f4836"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "5f10f2d99c5a3d8916e09ff7f46af46965da218c25933bdf21cbb952ddecc80e"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "de67b912dc70c2f06b9279b3474dd770a1603270bba5595b91fb2e17e590dc24"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "7d8bd177f8a53961fd49c23e0353cc3fb3ae4af15ce36e7d9807e00854454513"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "5362e456fcd70caf279d453329e60dd8c3944b8c68b4420a1a1a0965cead2648"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "13bbbe213938d141d3869c24a1d9b6746925a546ed4e4368a1340837f77ec59f"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "69f2d7076b554a79fd31dfa3f184d3a316627dc95ccb2e8dbfc9744666ec5d43"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "7a4fdc39cb4736978ac924cf62682eda203f15e2ada7de3128e0af1e3865eb26"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "9dc3f550189f7779a54e91bce34b6e03615a2d9c17f9442b594313545fced9f0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "a60c70de910dcc1f719722c47c5ed99193f2d7479cee5e74273658a0faf44fa3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "dfc3615683d18944d036e2323991701b561060719faeb7114339f55324f79140"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "994441e390ae0c3afbe62bf9767a218faa30337a90147cabcfc04ece302200c0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "70ccf078166f07bb210761e078fea67aaf25feb21492bfb510ccabf71c8d6db1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "4c998aba6f4a5821da4097a5a1a409f2700b467c1628b1908a7c293a02477d7d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "bedf925b831eed9dd5b38bdf79b06b19e50f802608298b56970307d5c55e0dbc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "bf94002e62e1caa9a26a57c277366be28fb40c8c5f18d144224fc3a713be585b"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "031ff1989b403c8cf4e81b81461612a8bef4becf74470fc3be60ad9fc7643cc7"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "a2b298b2ed1cd2f289b104d85580ed28ef62076422f7e5ddc380765bcc56e2b3"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "b0c3077aa3014b7c53ca993622535fe5f2086874de8ff6009ef5c068d0b421dd"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "22b6ec480ab0901456ef08155c8f0a7ac21eef510d62c894081aed2a4271bb4d"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "039028a315cb754f090b1ae4cab1d836c00d7f1753aebddfc08d1a9c7e88a100"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "16432e02e43bcc6a611adb8f34bda607e8b7f71c3f3351d64da61e6de719298c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "c5ea2e5c3d1119a2673464bffbab1a9b30d864c7ba7b21b59d8dc00429335d82"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "06789e963bc8bcf2ac850098724d9bc1a95d0f8466c9eaadfe6259a68932cbad"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "c488e17137308e8e0ea2ea9ffd578bbc75760df4262282b5faea931251fee8cf"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "27cc88c99d749b08db7b832e38cd114250001029d368a61412e5b3ee821cb13b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "b8645a422f041de2dc277df61ae95e6cf68d477b1c3d9f5b193f07ee2f142d59"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "818e806e778599ddf8acb213fcc30463ad373ec219ced4cad3b244f4b7050c3b"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "040a09bcb4256a7bc5d495234ec472888d77f54543bf29885272c30dfa05cd16"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "fbae2e9944574fffd286d36b9ccb2893e46c1b9420c2782ec700085ff6a5418b"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "552854615a097d53838ddad99dfcdd1da9fcffe9bd62fcc510707d22eaf8b4a0"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "c8f2f8755859ebc1d0d5a033fa7998a5bc9729d1bd5d7b945f61b3aec1bcfaec"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "ea74c936e13784c4d9bfc775bbc1541a9419c973d85e5788d121365da0fe4864"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "701e62c23282ab6409397ae2b7bc0e9fe7f0589c1352c072a938b29224ccdf8e"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "f12dc85162954ca9d4f5561a6caa24f21257533559dc278bf189e1d62e18f6b8"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "deb3035122cfd0e94eb831903ff0539a7f9db963445a099e6e3a8dae5368e2a9"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7d6cfb37d99c62a1bde5de9b482fcab7ec0e1b184b5df4e8b0511693162b61f8"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "757be3de1ed8c36ba86305bbed5359782400211628aa568aac0a6004182a4f25"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "f5ffbf50cd9bd6120d07ca963572220d010b1ac75ecaf9fe951b9c3a43ed47da"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "043bad4a3e2bcb3728ddbf5f8592577226632d1cb40c22d8e84fb6fa8df7f109"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "16777de649ef8cf3786209ab9d87d7f5f8cafd15114eac7623929eb43b25b110"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "1d9bc0452b3742514ba8ef9c7889dd2ce830e54be18c2377f473a12c9a8cb903"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "cb63dc24db525af45313d4ecd893b467f1bf0be2f5613fb3a07bb8e14104e5f1"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "66e112aa600b58897ee3f5654fc1f8b7f66ae1dc18c20fc54d082b75c15df04d"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "55b77d21dfb6f2b4902c2b3cb2d11f10e8e24ebf3b4c534a6ef2cb436a5f1770"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "5fa09eefc8c1661848ecdd70d19cb6ba51c5c5dc35e2f5a48b5cc00f65e71bc0"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "3d069fb258169cf8799d772a1d075d32d1a47ea101f2ea7708ea9ab2cc590e25"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "e08801bd0bf67cb57fc028378dbb6a9f1c3315222cdb2fde561e8e55e0f70551"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "3fd4929dc8533ddd0852741881f0bc4737f11de06a0d1752077f483a3a76d01f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "78542e83cd74ddda14d4d11c14519865651766ed5aea3ff2714c0c951430bdd1"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "6acb5eb7f01c7912ab086a91dc7ba41c975e47c911ab6cf5001a61496490c9de"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "0693777982d3174f53407339a480611b22edcdf23484d6ee53ee2541f3c074ae"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "aff7287740d3798d5ccd617d77f750cb0b8f014d2378d0e177cb679699385252"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "2b727662e95dbdde9295d60b9d86b32709d693c89f0f0c92fc19a8b24366a15c"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "c18e16f4ee58fad1beeeb4aa80fa6938aa50ebc39ff0490d9c26a8da46e96c2d"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "fa5c894ceaa89b33370167806c10e311c7c79eef76f10bb47b5db7479ec5c2f6"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "43e22a895db26c0bf2d45c6be36bf70e0253670c557e297ed1f93a2a5dba9889"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "1669f109ba71c0d14471efa542de48191b9b87b3964c2c82feb75c31918db4d7"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "a40f6e10ec0f9fe499549d0bf41ee283f65c0de59c2f1996aa3993f4917e702b"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "5a7d05bff930aa9ad7cd5226c4f18451a3f8b599988fe7b35f0c8328a6bf70d1"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "3516c82a3e2eec844c707ecbfde7e0965290ce072c8ec5e4e572834b78a5e0b7"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "0fe302244189fc41811ee447d70072310d46538f453668292ce81a13ad2e334d"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "9747d1f82933ab958748cbc4c5360bc2c423401bb2d5c7276bef83437fe13fe6"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "e4e5c297a3bee6154e30888ce6b3dcb05bd5eb04bc5f211e20807b5ef28ca3f2"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "2de7b13eb81f70b278b67b5fe078969d65967fb8c17227e9c92a620197d715a6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "1d1cd34b55f0fb883b17d0621f34361dabd8c0e978fc90ce0339f5901ff48765"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "323f020f871e6ea0671dfd53161c0e5c6db76db7eaf61bc425cfb75083bfb96b"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "0039fdc6022fd6dc3828029a529c31a6b2f7b76d757766fe35e413a777ec6eed"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "d6204ed22a07a0201904cd60f88d9fcc6fce45ccab9716599ea76494c54fafbd"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "b833423b40d95b770e5ecb67098bfccdfca90f9cd1feee12e38690ecc65927a1"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "8c2cdca41e267837fc09c94d77b4bdf2f1f35c24528dc78068df3aed1f908a24"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "635cf892f48b33ff4c7921e29e03285543e4127ba8ccad1397538306fabeda60"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "056891c176d0ee01c089beda6624b6336fb78b1d7fc0a9191168e3104c54c706"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
