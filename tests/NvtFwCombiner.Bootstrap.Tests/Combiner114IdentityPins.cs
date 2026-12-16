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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "07a8442a8e599fdcb1b0c5a369ffe0774dcdecab96f7a559670f2107e737ee0a"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "7df2d6bf3f2e87477258ab867ad868975a3c8f36d9b1adf1618d7c5c4ff7a004"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "7232389549dfaf578a70d90be7cb27cff4bd496cf46b5fbfdf2a81ab01ac5632"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "78eb3976c637785ee702e6536631160e97e2c71c0b77a78d3a61d4a2bd3414a2"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "37a345db787c6ecd4569ff7c0a2860254f9c8fafff14e5086f4b0c6b65adab2f"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "863cc7a960a0da1e162f7c0bd91b9e4a320ab240e567e3b2af4e39f03a4da355"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "c5ba00de6e1540e56d6050d09198bf0fd6c73c9c5c704f854de040bdd7fb9660"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "13dfe6e604fc2e7078694a8cd77f2693005d420e9e7cbb500f1c218caebd7e66"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "b62ae2d6f74c04082c37cac36b969897f790d8f67270496a382e7b49019aa463"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ec1e6b2f2adfbe063c9dd853ad709cf28c4de5f8246c804091f61d02b1e51d36"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "47b33327f7dba94bc380324bc0e4ae055b7fadf5570619b0b2ecb3b8beaa3f07"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "2552747bc91500ccde9653563ad1cde4267c669da28ff6c3afb89148ab7f4836"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "5f10f2d99c5a3d8916e09ff7f46af46965da218c25933bdf21cbb952ddecc80e"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "6fe10fd7cb0e518784dce482186c4cfb976101c82d03fcdd4e4a97badc47acc8"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "0c553591d18c0abd95ea29bcba3324eeb0ae9cb0f457ab5fd5eebee4d81f5c73"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "d961843cd69a38396c2e0473389cc4220aab7e14ddfc21e614d4c47c5505d4d5"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "9182d3c46c3017a8064fbf7a7ae6d3af20a4116e8ec534fc8cf84d3befd4d486"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "69f2d7076b554a79fd31dfa3f184d3a316627dc95ccb2e8dbfc9744666ec5d43"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "7a4fdc39cb4736978ac924cf62682eda203f15e2ada7de3128e0af1e3865eb26"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4fec2966059af39c8c7bcb4a7e074c47eed5da1f92368adb13549c8e4a3c7773"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "f7b5bd3ecf050ef21b3f10a93079be12b22e4aab3dd366d447f3aa31e8f9d130"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "6e03743ecd4be25e9fa283f93ed0d087ea2883aeaca1f59cf335cd3a7a7e3c19"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6e1ee6c23f473d860d019d1954552cfe483893a43c8d3a372ad6a718bf1b83ed"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4bd257da7319cbc6cca8ea5a2bc0f742cc8e50b32df623d51f2f161fb4fc4b7b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "166c6123f30813c449d38cc2f3f984b7607e5fb839cc5a97bf21429716b9850e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "3fc073548ce71d446596c0bc68c4b0a0debb590d48f1660495b0a051d52d8b7d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "3803e9715a0e2f6aedadc1e5d25bc043af520792c7ba162b05af912c6a469b1c"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "031ff1989b403c8cf4e81b81461612a8bef4becf74470fc3be60ad9fc7643cc7"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "a2b298b2ed1cd2f289b104d85580ed28ef62076422f7e5ddc380765bcc56e2b3"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c732562718c5a0c564efaad7dcfdf503024a780210058dd112eb555f7dac0801"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "d0fb6ddfe1a53e6c67dc060fac7358cc8956cab77f1d208380de30023088ad14"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "6de73987d621a4fd905dcbddf621ef960a981f69a081b9b0e15960778b927738"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "b8fa09c336ae52440bd230bd1d51fee152fd6d771133c1ccb00701d26edf861c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8842b62a77e7a3aa2ee31d26be8870c724bbfedb00555b6c06b65736526a477a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "3213a2521bb75eb75539b7dfd218f314e2ff7b815508864ca29e700269ccf7d7"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "c488e17137308e8e0ea2ea9ffd578bbc75760df4262282b5faea931251fee8cf"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "27cc88c99d749b08db7b832e38cd114250001029d368a61412e5b3ee821cb13b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "0e15a896bdcbfadb3b52d91f990c69e8f67245b9aee5e4c98d26bb17e1d0d489"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "ea27a8f6a43dcd2143af25edf3e6173692ad69e7a2da18fd2a8bf14ccdf8b219"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "c20e504f58c67eaa06fa3d368ebe785f45ea0ffcac609a464f5ed8fabaa21bf4"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "1e1822891d25f0c048f22ec5293f6c007a4bea5362d7f52bdae554712ad5ea41"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "680c03edba0f8ebb136f5c5814322bf8e4f802f27f56bbfa72a32f30e6a9b907"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "179aae26438339ff28591ad95c56a5a37e42e1495b137d4145ffd9d6bfa818fb"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "ea74c936e13784c4d9bfc775bbc1541a9419c973d85e5788d121365da0fe4864"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "701e62c23282ab6409397ae2b7bc0e9fe7f0589c1352c072a938b29224ccdf8e"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "f12dc85162954ca9d4f5561a6caa24f21257533559dc278bf189e1d62e18f6b8"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "73c153f0559ad4cf49b0c4e3d26f3a23ebd84084e44a172a54ba8bb865a2a359"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "764e4949572e282db06dcf5e00b2dc1ccc9b2c8565af8c4307c6f5fcad310f9e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "46d7ec2a13715ff5a1ca4a0dd49eda9165e81019190a12d53014a62d71d8ee72"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "f5ffbf50cd9bd6120d07ca963572220d010b1ac75ecaf9fe951b9c3a43ed47da"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "043bad4a3e2bcb3728ddbf5f8592577226632d1cb40c22d8e84fb6fa8df7f109"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "16777de649ef8cf3786209ab9d87d7f5f8cafd15114eac7623929eb43b25b110"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "3330ad45a1756430e9ab5c8d5d1f72acce7bbb3bafa0c3d62de3da9190dc4585"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "365279cd2ab2e8ebaccc9b6f24883446ab76f56be211cf936f2b451b3cdf3953"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "66e112aa600b58897ee3f5654fc1f8b7f66ae1dc18c20fc54d082b75c15df04d"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "55b77d21dfb6f2b4902c2b3cb2d11f10e8e24ebf3b4c534a6ef2cb436a5f1770"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "ca38414494937bc4234dc68bcff16404de977e7d0b9cce654da37a5c3a19b803"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "da4af6faf6f73a81aa0bbcd24da28bf1670e18fb772251f58b3532bd8a3ff6e1"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "55521a456273d33049f56a6d17c834101766180cd9773bffdfee2b68ee0af2c5"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "756f02bc237112e8ee0226069a9e6d32261fac16003151caf4948ab5a5e0533f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "0f0b829b872e7c57bd01ceb7ee1c14b631a5573929cbe3c2fb3427d465478823"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "3ee3a1279969090d6c6f63d2efb8346d885f4e47706d4f4bd6a5e06946be4c83"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "6549f8488558209e92a83286f0e358aec9988e25fac1e1131aea456e41417483"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "8df33cd8b6384e370ef12c683719df195f89fca68715500e32e0ca8e68704f92"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "525e512e0d3655ccc9f0e7add876ea53b3e08235ae6bbbfe2c5641b0aa0edeaf"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "b6bf4bcbc04e4e5b1c38e4e0f2aff5db39e3471006876d239ec1d154454b56db"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "bd5698cf8745c5dc8c26abcfb2574d03210cd791ef00c334ae36d6edf1ad1b2a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "351bfaeb2b0893ba8cc056bf105635f16bfba71f95291545d84f6b63f6e22aa7"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "cc177c05ce8130c3f9bf1b5989ba744882f3245cfb9db732627bbcac54d8e906"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "a2d4eb3ec4e2e5e2867a1758fda54f4300c281b5c1a95fa5b005d5021a1d0381"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "f0a46d63a24bdfcf67b72e2af3b4bdab3031b9f2ffdd37d0d6b3ad4e601a9a2d"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "9a8fc302ca27e7728e30044e5c5f509d2f890c693191c369b3462083422059fa"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "8d929c1e9208006c5e2428b8742180c7bf7715f4d749bec5043fde0256e0f9a7"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "05186c08116014f079a784185359b30811dedf143fc23d50d9032a1a968b6442"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "ddae3abcaf970cf222505cf0d2c2e8a066221ed8546766f9a4328fe94f1d5005"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "c9c28cf53cbdf50a8102060ef11ed113fc20704c02ce646e89d4a29f82d404b1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "c7ce4a5142f074a55f31cc173898a48f669ba16f33a91b5385530aa0aec1179c"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "438a0458355d31726dfc3265f7c80dea57b2a6d43786b60a238bd5054a3a15e0"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "019b516a92fe7e7b43c58cd1f759ffed88a592bc87c4261d8dc725be4fa6db98"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "151e2ef0b3635576dcd9f1597aedd2714b8c61e8b759bbc6d2ab7d7c8ca9cb88"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "af7433f4f644b58c443c16c40570eb9510fed95a1eb47c3d48d5716a4a21323f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "594e421212609496f73643214f7962e88950afa612a1074282f4144ca0bf8a25"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "8afa49eff20572a7d6f90ad605921432f391aa13d70da99feb6b9500878e97d7"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "7bfb2df15d4ff46e1c8dbfbd54a688eb3060abc87b093bc3ea8bea2ac5b9fc6e"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
