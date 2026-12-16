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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "7ea1eb936de45fd17b4142119040ab806ae0639af1ad736a748b232ade8fd482"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "c4a35169858877173a0d57787ade361ce6d7bbbd5675bc354d1bc39de9814527"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "3764185d5f2510443542da3db9d6d3c2c0f3d7c242aa79547cb785229708f868"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "b610713e03784a0beb5fc62a587ccb7d53a8baa6526713a66350621c7d968450"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "ccc4e679f6f8065b88ccba368c8cc43855d0d085d7b938e0259bf1aa87e0d5cb"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "c8980bc9897d17a88603b8342d108041f1300766f1fc596ca25a511db008350b"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "c6620b293b2fede43ea30d7d32793f4167b5a5b4b632e73f5ed69ae5b84fefda"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "963c76d1f775c36e394d36ce20df22fe72faef8a10e39f9f52255ca5f557aa24"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "3171bd8664462cac6cd6deddf5be15707f885099c8e51593212d8259489262cc"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c2bfc5fc5a79d14875184bbb5bf8032ef85fea259985ea6112187f42e7fe39a9"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "0fc73986c66e5544cf32f0890840756eb606b90ddae3a21b1132372e9a4ecc1a"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "b6734080c2b8f0c25013bad950161e3c00df031f51b0b4fe95c18a897d18b00f"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "bbf643bd9e08290277cf2d9796e91136ff8080cdd6f58e3ce83fe947db71568b"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "c746f2420ec12c1403810afa04a26dcef0259f5558100aa650be33f892739029"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "1ff82b27e31c58c24fcea156bc4a33e6b21b6abade14efb39ca558d2e7b3c9a8"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "59d59dfd95d04d801d1e8134f8a81032ea95deba405cb8384ca944496b8259bf"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "0479c9fc7e672f70e5df0eb02df29d9836aec6a84a84cb081169b36e7d7aab76"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "b6641042dea190a2d3d328c7a4f3420b4aba4a99e89eaedbd3b202de1f00b3bc"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "1b3348abdfa137a599f0f4af247c65b936cf7a2b8deb66c3b63b22da2aa9c91c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "58b9f6e0bad001c2ba24d5280042dccb835a00ee10cc67829bbc0c1850ad0706"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "79ec31112554075b83bbedf62d786dddecd93b4b6ef4eb07c74ee9b164ca3e0c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "c99a9569dc03a3f1dec2cc01f797e5fd1584a000d0ad1b85b6dc94b84f5af785"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "86306ecdb19e944c6f2af3e717af03b630d847e984ea58419ffba16d63d5c39d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a9e0bb0b373b082267ee1b6337664d936a97349071c82f8c04dcf0863f95e89e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "211ac182d04154d783b0ae2034604b16bdf618261d9cd97d9a35d6a82db977b2"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "acc47448d9c10de35ae1169cec689bccf05b42ec8877cafd97dc88954acc8403"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "fe78c086d7bfc1cf143da36d7aca0c749645a5ce40bac187d2a16a121ccbc747"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "1a13aca54fba07467d29a58cc284ec2a56535b6c5346215893998897527cbedb"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "39e68022316fbe2d8fe16c76ef030e1a39ad8892bae56ebea0c18541cbe9cd82"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "c2f4744901433ef3301c75712e452771552ad1ecdf378f1ba48b305a2e1a4905"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "b06da44a92c84702de9bcbb72d5699d28a7579eb1c49f3aa56560c41f1f5cec3"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "ebd832ef397cdd66bdc666b5ca07f9059dc96b3aa9f82865c1dab5205cb02197"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "bd6f86d07930ac52c412cfae36cf6110ddc9f13de7d0a8538338eebd21cb7aa4"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b7558d0f45019daa50fd92447945c02061633cb59cf23bf60964779fe1f605bc"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "11497bf5e688bef9a374b70717c781e2b992a34ba6fde97fde41532a14056d52"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "ba8ec4fce2520b32cb50267f7d3c05d31164b36d90c5d4a20aadce2b5d1b960b"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "aac5b59b0305c7e7eb07405a8753e146de04edf29755d3587068f136c7df07b3"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "2a7f236417503b014d65ff0b289a97627290e643fc216306f31fa4401df18be7"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "acb10ed14a866ae9b3995c65d110a10d36510a3eb43c4ebbcad1c0ccf3502c96"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "56f01510a15644f5d86a07250d0db61c57db9cadfc46d4b4b6f6b4e4b96cb979"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "f2a614bc2a35b6c3386ba2b37d17828083b34be6ecdc33c255c7489721929024"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "6036fbf7aa78b1525aa8479c09585e09fd2d4859f8712153ae4602ebbee19585"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "82644f306aa82a98b06602b82b3e9b609f158e35ad3a23873aad4bb0ce3f630a"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "405af6012ebbf73e28c708f94cfebae05a3003f3eaba76eeee3fd0c5257a20d5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "8e1e02670948c397e53d7c9300d13151317add2363ce816a048f3c0f17dc7cee"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "bf1ea3e88caa20ceee7eb7090598334ae38d84f00c4aa1ee5a91194dffadcea8"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "78d0c57e8366b3fdea746772300dcc31338ed6519aed9865c61e5b110637a321"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "122bfc7a3396e4ba1850727417ea67738f1313e4d925c911af61af7ed2ca43e7"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "dc40992d57f71b8f8b5847a21bead14d87d326e390ab6afd90d93c9d84718bdd"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "f97d167cc6ad7a52d6b5a471f8e7f99a9f1c15b4853a6fe4059982b85d31cf0f"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "10c0cacdd2664f2be11fafb168ab1b9b42b6a7d881e10d7830d086ff05c13f2a"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "5ea80d0749d33b1dc68de0c561bef11c08e20e9c3d95f0d584ef2622932a5155"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "522089fb52d31b90adcd0fa80a92b58cd7c0fde4a8ed6eccdf3ca8b96e30c4fb"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "b3af39346ff9ec050373fb88a02641c32665ded0ddbc1b57880be40e8449c9db"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "7da54c3bdcfffc448b7cd364a77a5c850dd826483f4f24559f2705c45cb32e9a"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "752fb60fcd024bf936bbef3c2adef556480756f9049f272cf9a9b97237e1647d"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "6e26234d52010585f7bc1f55481951e6dd760588ecea5c3b4aab0e65bad85e9d"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "87e15a48edda18c57dc4303b2b4dad800335ee9806879afe899099c813831089"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "3dbfe06cd80de2b054a8a0f98faf063b63f2eddc363dbd6fdaa893b52e3ab15f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "9f326292e6af5eb1e64bd9ef49d3297e0c80dc7d16699536a5f79bb15cb853fc"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "d80aa2143755085a0c45f3b94ec299e091da1d0736c8288012784b8f06988538"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "144d79cc08aca5603ac90a220e8d7a7d7598bd4850e0b54a53bfe8b86323d3d8"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "e325c8b9c0f022670adda6a0c27c6016b972da5782c11cc0cdbee8ecb13cd441"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "7971f547c967a0cc6da547a41f40c1c8d0c0a913045e63784a7c39afbe062e42"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "cd8718f017a6e700164a23f68323ea650cf079f7fe002804ebb0171018057f64"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "178448cfbbe36fb7afb1df4c7144ff450f74e5e436e1e23ad547f25cb9449c26"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "84b49bb86b50f737aefc5a5144576ca2156f987be372b612dca7ce2307510d28"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "c35d7bd7b7ebdc1ea8ccb2f5bc9b34dd7ccd6c044b39b3ef4829dd6fa5bdb242"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "43b35d69003ce6b225b97a1a6d01f7e0c5407603b4aee53d7c68fca2cb514b63"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "0c5361d3e5f4de1c62570375fdaa849c366313fb51ae6b62ff43457a74b6ac7d"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "5d2bca4bafb5914876ba10437d2ac71df8c808e01127b74acf287c0a9b6e4c03"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "22de93d1435e9aef0861c3ad3fa1b4e343352b2bf23e1cd37c14a8087c31ea72"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "bc096c8f79ac963a31152f886335fe47c069f9b798dd5bf9339b8efd29077028"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "66c59667883b272e04280557eab07e56f5c77981913d484b5db2870186a9badb"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "eb5e9e0de6c8e2a3b927cf0b65a47e67b05f720c193a0cf4d64d0836ad33059c"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "6282ddc523e7e7c017e495243dde9ab7d0558933b9b59e4ae02a1f3b779365f5"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "7152ad43ff83bda89e6d604e84419db91626710dede6ab259f31eeb68f237928"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "546dc6ac57650f25b2496336e4c69ef2e27b4375c47363a1cd413bd46d0ce554"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "3815b59a71ae32aaf70456469c39d47b7df81671ed0287aad391030c9a9afb61"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "03e6a30797166dd89f9ea4530fecd0464b7c7fd645c8fab67aafb6c061be27c4"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "0b29b5725ccc42324d40d5d5dbf33ee3ee741792c95bcaadedd567208e6d8a8a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "c7507ae107f9f0a7410a8855974d3a2d4a946f1262c87610912ffbb3216d82ec"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "9515552a4354afd20ca821737ff9edc564a3c6b807b47ba4657a6f645deb477d"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
