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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a4edabbfa07cd4eb56ac0553522b5cd51a8187dcd7326326fe3cf6048c5b1926"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "33164248c73825411008adbaa927e43ea712b4ac6d279191a6ae7a1c9a69f9fb"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "00350d6a931503077ce8ce9c5eb0ac8e6c24bdd281d2ddfd8b1a14fe0233c9ab"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "f2bcc97280c347606674beb2a33984bcc507ed11a3c2b990da7e7abadd87fbf8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "84999ad50330d91849310efb15019112716351771a54cb3e64263de5f2c346c7"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "b8009f3d3a00bb270696f24f7344b42595b8cf0240c98352a65802db85a8916d"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "45d62179ca539bd9c93c07eba110c37cfdc321aa5b854fa8209ee1049b829516"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6c34d42cd9e64a179c8a45b3c5423fd4079a660df9be74b06734199f0027feec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "476e2a11662558b5b2eb2e15361d08fb3529f4867c3218cd7934329e225fb092"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "bd66ef67ae4f4d5767d8a658ea5df75575613c76e9aaa4bc2a574509d65fa3eb"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "f04fdbd6b7086f6bbf7a083b672c15f7630885c810d3660f6f3f0df9693b4483"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "738dd0dd7afe38e5fe207a978fa608807bbbef4e4867cbc65e433497ca95bf21"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "475c231667973cce4e29057c3fa335afb8c442cfe4e00a392040de755a8638b5"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "9584a8dd10b303ea18fc126b768c47838035ce37dd40ebd1213384a48ae71882"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "95b916ec47a196c2566403352c5f50202cc9cfe63c8abdb7b78b086131fffb09"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "c9756d0d6202f295b0d2f1d7111ea612c8a4f73f5aa83e14c281d0737ab62b22"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "7261a4efc71753759f0f043c96cb1f844c4500c117f1cbc3ab5cd22023df316b"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "06aa5cb5261f9deffd569c6e755658aa4778f7929e44d2b2472ae659f41a7a94"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5a4fd82af4643492c09df0eae19ba5c5b17198504c5ccca1430f8af548a1d987"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "cf15aa45300bcb962d52c0ae769ba3c8007add8ecf82d939053731eded8fc975"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "9e3cae2652d34cf7ae40310190058aaae9e0012223ba140e47b9673128a00c70"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "d84ca8198ffdf2e49b97fbdc532209a29ab70908fbd8f56dee7e3191e91a6bf0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "8dab54b2d9ffa65511f1b853e0019547f746902d5ede4b5a1b37cf5637d71adc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "75169faa7a11bc75cd003efed1c012938cf2c97abc38874085c79266f8049335"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "67c7270cf8ed86916287be041c7b1f888e9e7f03d126db75810fc2b1731c740a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "07fb367494fff62d503e2219ce50e6c397e471ea8477e4fa852d082e8a33e4d8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "3522aa4c496772d74066213ce66d455d64429ee0184e22bb05b61ecf4aaccc99"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "bf732bee5d3a84e04171199709797a7ef9166fd55688be38021120770c7ecb3e"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "18197d6e2a3e925fec59fa31d4d98cdbd61d27ca9aa27c56f9cfa96f2bd4e4d6"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "0df4ee15b5d0bae3ccff68c1ba98a980b2aa06f3cb66e77658bf393ee5f8f3a2"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "ba0ec3437436bf675297769fcd3552a06652d19cbed70ba230e153dceddb3f67"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "49bc153cf5f160bd0cdae70e4ce0615e03fa9ffb9848a9cbfb24a5902f1964da"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3fa05618574bd4a15ae3aee5429f5c48ea0ed05583537527b3429fe0fd11cb10"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b3566c5ab19295888f75f0ae2d8d8bc534a7ac2e0ff1554cb24bb0007331953b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "d1bf0be66daf5a8a1cc6ccbc8837a1aad3956bbaf21cb40905b2f932808f1209"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "fe7e6209c657352c3f991ef1ce3b950b14d135c484e32effa0481476f60dfb1a"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6f69df456f58934a2e901b6a39538935bf23b798c4661b78b82b3b730c2afd05"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "e317741dd6e61cef0f901e9af2fd4b00b44d2ed3ce85ebffc8883e1d17ca8c2f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "37c3c0b21ab96d5aa5a1989c44a900ce3705f61997bbd926630c7810725d1223"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "1d977d27e7fd0eaddbe52b8b6501f54d6201927c96d2cd2e288c13fc55ea005a"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "b44812f7ff5828de837479b62e07d9564af0e592c7cb757a6d96b91b8625b9e0"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "b7d4a135a9561a103e575da661898b352f3b52ce337993ac45e3416de11a3214"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "83f4bbb7c93a4502339b2aa137cd6fb33a2d9490028a39e17fc22be74ebcabf1"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "b2e0881464f4d6ed01c5e3b525d530423975b3270480998f1f5cfd76527abcf5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "25472c4a4899eaf91d88f5866bdebe2ee62f957d9961dc19f2dfffefe176ee46"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "45adf524f1dd942f266675abef000158047220e4655b3e83fc95b4a830721eff"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "488368f7f8f1420e42a72d43423fb96ee6bb3204ab2ba21a39051ac9580447dc"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b54d6b0c431c8df176f92ee6c0f983f9fadeb07e782da782cf03e02fa584044b"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "342091c2860bee3521651058d86c6ee0f1087faf5e960718a7de589cdc037c67"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "cb7521d1bd5aab13009d96ad1993ce1322e7ec0dd23726540bfeb78c59632296"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "601893b0e42494d48fdca4a16b638873af49e0a5b8efd0fabdc1d03413571883"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "2799e48e0ae97f5748fce3ec73564a075d9a6b927410b3a57f31f099db7b856d"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "6feb4cdac53f2d60834027d2e1618c85cee6722462cf980acc0e3dc12683dbd4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "29cfa9e86b6f6a2b7b2e757d91b2eb3471297a6d482a1dd518ba0de866ecdcb9"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "37bb0750668be87cd43b3038bd07fc4890b869e1650ec53390f31db10e878a3c"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "6ec9055e3ad4e35053deb7313f67ac836d559583d1aac4d834585178976494ed"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "39faf5436912c4a6b0d62c08536ecea35dbeb4fbb2fe5337c66319008ed0edc9"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "82b651d67cfac8bb90b3ad2e98a60e3d16bf21042fd36199c47773e194c403ee"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "08989626d1d1e09cb79b9a01fb7a223300b2036c6f3da8d874e3d808a1120015"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "6891ccc7f4ec1d1a8f200b5ef8e577a549c5d4b2c5ccbd28df3a09bf50ae26a7"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "a76fdcc493a24dba4452eaf8f78cd1128b52d9281db14fbbbf0411f331085caf"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "3999669e1bdef2a1a495ed8e25842fb952cef9ec86a05d42877e252b3e79c220"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "945a8975da4b36a7b8ca44b831f6afa36e46145204e1e720922eaae469c1f2a9"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "35c1b1f662c2b76dce7d99991736da0a06a427fb64917b98eed59f5e7498e7eb"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "4482f5c28c17be8160bc858e5b7437846c2c3c0fd84dc4b9b17054a1d0554cfc"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "ce637d9d8324af5107eac79f2324af92210ee143cd3bbdd89a94ed845f873ce2"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "9c6fdaeff324ccd83bccf163fdaef71001632ca66d3138cf64c9faefa55b6041"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "e0659e35519ab4d0718e351cf7be15c39f7f0dd48830128c48846fe045d59b93"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "c80c5963b076578212015314020e494a10c425cb5cc89dcec1224553bbba7a04"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "f67cc5a27b5c52d120eca890103678f2bc4f86862be5b979b43b3aa881b19b48"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "2aa033d435021adf615d8188c67273646d937d76376971b3dfb546b2d6188b91"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "3f17be597a538c8b2d69ebb1e35fbe4a71077c65beae62d6b7912f9879d2781a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "9d207ab97fde7dcd56833e7851a4c76bad5450a36ee8bc4ea870dae57920e363"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "803dca6ad72c94ac5c5ed3470be6894dc1ba34c128addb13af429d9dce6f1983"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "41eb38edcdaf6cdcd1d8f0382dd2bb681a0332c57c3d7d46df2e5466e5b11870"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "66b94821efa5c0bf018f3649482388e89a605a47bb5712ff1ab2db1d70e7e447"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "6f01c9af8ef063354966df7f61de17956045f79f3152c4279b59dec6b7c686c8"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "5ee6d997bd030851707414b535711f7bfbe221c073249938082594670cd584fe"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "d5d5d384a52b70a88c05bebda035f003eadfc9e1864b7ce1489d12021f38859e"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "36b5b062a58594f774d489ecb87d8d6bd5e2bbc3af3de2fe7bc27c38ed2ed537"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "1ffc09fef65d6ef89a53392dffd789fbc2c2f5e0b6518fa473285e3e2a806871"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "b11bbe0ec09cf6f506c363740c9e8ca68a1177f9286fef03a0d5b721ddb75cf6"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "0795f69bdaf6f7ffc5deccbd27bbcab92251cbdd7e50ad9a19d14d52256d70e1"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "90172a6229d82bb8395a78d2a10d46f642afbe7c75a14f98e705a5651f2e1d73"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
