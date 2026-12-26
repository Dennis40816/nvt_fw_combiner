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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "e8c0b2777fca10bdfd52e562429e4bebd1af76ddc6e21a23483ad5cb499eb744"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "05d065de719ce8c8de539fd9216dec98b4836d6a9599064d8c97ddbfec4bd1c1"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "e6de59c0fdcef779e0cd592116f02b55872bea73d848d7f991111d03ce18a9ff"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "14cc5ebbadb4db791ce9f501d7406c4811dd8f176fd39ac2ca83a3f085950c97"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "deb03129d5cf23641b42c32786d69dfe1ab0a521f5af58583bef71af2c06ec52"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "f013089b79e9c8b48e4778c19f78466d00486a38e775d6ffed18b1fb08e2dba1"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "04a0ac2cc3dba60d548e9842cd94822ffb8535318486e1b2f847368424c0bd41"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "74f3bcd3d23524c887a68fad4304d299faefa032875e8329d87727e7ec4facf4"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "645445c1d16b14bffe115fe099d2dc9003c557e95819dbaf724fe361c22e57f6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "c4005c3c5fd578ccb8db7cdf51876e85fdbe699125c8990de8737452e07e11d4"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "2a236a3dfbaea6f22b6ba7985eb432466d45921702ab44571d6465a802d65810"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "e89ec4f409a2ddbbb6616a0d983006f582fac4fddebca63e89623a71093c75ce"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "770cea29bb9f07c045eed0d5d981435d08f87b8f50a28bb98dc074d36414e76a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "361993a40eaa1e830348b4b8cd9916bb76277f87f1c9438771f79f26cdfeee6a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "978d8b009c0cbee1d4c375b9b83a4d9379e0af7e35f445fccd8af6a931ea3f1f"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "a8e0353a7db7820220a0b0cf06a17cebccf1932c08db5ee68047bc4db3fb122a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "d95bd44891314ffdc16ba8d3e60c23d894618d2565328250ee9a273688df2d25"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "b0c8cbf90aea4f1b95e17892a1a5f282b7d3d38da954d2950f916fcd85aac6b9"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "0b6d8a3e05ea27ae9d54177894f4670d254f2a5cf9c873e89995e66475ed4330"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "5419eec239bc194a048ea052961fe17efed6a049140ae109befb7e374d6016a6"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "e84a2ad63430730578fcb6a5c0f0776fc307f0c26fdac96073d5df1a867bb5cc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "12bb48202867ec14fa46f34fe77e8cba25c2d18f12bde67e82847227ba869cc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "e2ec7b03155402cde6a9c9973c6002103b3210b4e4828b79721594b433ea1971"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "b9a95098350ee476c5438d366ca048b36775c4c256b35dc1064b85e7f197835f"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "6d86882a5a186399520e03809985d5fb8fd19caa3088c745839fba27add3db5e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "9765391f2263f2b3f560078184d25d870e3af2b1096bde4b68c7fde18a678b10"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "85ce3fd79b30aec0cdc3085811152b921932dca74125bb0fd0008b9cb105ee54"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "9b879fac1a5d5b1e08de389ec26a0377de4f3f439656c2bd4b179e974d25cb51"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "47eb83a6ee0eeaf06087333e5b9f37c545212a66296b872a7229cfb09c177c43"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "19d45dec902c38d9f2eafe08105e6b13ee365754ab25ac34341d508917392f58"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "cf72ac270586195fa0f77c32e43b57ec4b890748684fed7cea29920434740e86"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "9b07afb2bafaa3b799ab79959ed7f704205043c83f658c255da4ef34a8ceeae3"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "8d1fb3d60ca0ada55576f4753aff89e36f8bcf210b7796edd726e2905d9afdc2"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5e3f364c9f58474c4b689f938d00301eb49200e89d994db815488033b2f39ae7"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "e1055f55000c9f2578293b5f1acfc4a11f974c59a77a0f8e6387ac3bb2814429"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "6b42855afa05e9c648b372c4d73556221f144ad706e215a3fda246d79e288408"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "b8a3cfbd0a62ef7c43f2ece4a822e0b81ebbd5b91c04d3a1d017c869757d9aa7"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "da31eb0a704ae1f5d2135d04c97484e7a0ef4c1b6883130321932e2b7848fa22"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "305a99e8264a8c2cf2987f4941e74093c4923f94d1ea2d60f399ee82ba90a0bb"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "d42bd853f5d2882d4658e65ff9fad662d41a867e6dfdb9ce723481f8f049a001"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "62c38b28442b90d545332f53c7f219cd359b64bdda28121245906d712e571ed5"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "b9439d1a48d67988a727c1ad8d203a7ddd6a727e42fdff010213fc0d78ce0ae0"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "82a5f21cde81bae1bdf62d66d452c6e45d36ada8c6ab2c6d9926d6a9eca1c0c9"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "f2dce496449e7e0f47c2f5259e768049a3e50a81b97cde7238311d4e61211c85"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "bb0a2531d7e345733e5815e8fca2645d4129b00735f3610a6d4b6dbc27797f7b"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "937015857eb69e26f7701b95748106fba79bf1a93433686a0ec27e6c8f4430b7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "2cab74725f700c6106638e98c1be333953bf59a59b247da07f7f7f74cc64e375"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "493e075caf81bd4284acd657867902575664ddb40b64b614b3c2897d9bfe27b5"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "960addbcaa6f9513fc858e07761d4387ce09477d492f070f6138f30bcd278c64"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "ccd92ec41c0801bc5d08a43e7c5708ed12b4727ee84fd6098d51fa00e29080ce"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "229f2b972981deeac0c86d5b0c6f3ae8c6e9bef227f4ce30059594cca4932377"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "1898fc24f3288cac41154407911ccf239e0c103e7822a3c32ee88601fc88c93c"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "276e05b7bc58e09c94331a451c068299bb820f94c7b17bcff80f361a21abfa71"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "b186eb3e6ff577ec89d4c77dea9250e3e6afe8ebc9e04facc3441f2bb44d45fc"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "272f59b7b0d796e78246d1b7dace9513ee133852e0e8b3982b27ec0c96a37cb8"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "28b4d5ec582c8c502a7ee18864b6dc3a9e89671f94f15766a5a7cce17dc98b08"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "abe3dfe1f892c68d7aacad644eb15ed9597f70a047e814932ab8aca1c29234a0"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "517e300f47978d4cc801ef5ec495b662efd6501234468826f27cde89365fa666"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "62bc88fc1ccec65e45ed0977b6c78ff6cf0f2972ecf13d1ae3ff3ac6e1a17a36"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "1b94939cb75251c4d0e2959d3e1eecf30d553117cc3e4b3a82f9c4a20a2289b4"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "48f07d36376603f7228b3a480ef9618457b3916b38697f9d59f62f606acda4d2"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "f90243900f065b0b8bbe308c39b8a2dbeb89c3e7d60e527161b8638ba26a21f7"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "458e63a9e6b6c53b4a23c1bbe8a078c9c5544f0d124464161731318199fbcd17"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "d9ef053c99ad37a990b8dbd0f5b2f451062adaeb7ef3699be232a9da6e0b7bfd"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "91f164ddf622bdbfc6ee70a62d632a0014af4810ea16eb92401e984ed2be79b6"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "62ec93ea1764079dab9892a45f9149b236bb3131e965f4b8597ed5fac4bba77f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "fd99cd6034302518c2b4cb5e9e30b00f21fb58909ed63983d8b514f94f5ef907"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "dd8efd3dc482cbb5597b3119ce665f697a65f7f7eca4e4f9d19f29c64143370d"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "11fee6bd302c64b1d297bc4535ef5fa3148fd9def7b533ec641c12563c8a1f94"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "420bbcba8aae0c69e26d250866fe6481b15d4b99d928d2bf2a4995419d657e09"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "5bdb18764c523263d05b3ead2951ad1d9bf72a8b5776e15dd613b8a6ea547b03"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "87517b90369ebab792e12b45de614d4e510f3acd77b18231271fc31e8086e818"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "1fc2fa92a5b1d6831273b3c5000b0d4b41e2e212ca3d30e399367ecc83c45210"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "51b3dbeba152abfb02f5b29d6ad898a64d3bb9b9f2688d58662ebbe7ea214a80"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "78363ed896e021f937a0055e3bd693aeea62fcef57785d64172f8c2fd566ac28"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "151f71baa5e3ffb1a0e89e03f37ae0b8ccca187a3c2f2f1176f02b734dd40d24"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "c3a2ee9a7950c1fee6ac9fa3edeb2d5fe671c74a1819972aedff89907acbdef3"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "a5da5f69efb7fed9517081cdff58de83e14c792a87948eb1d52db5769ff0878e"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "7e46f93fb78f1b176e1eb429e22602c7ff165ee3d83fa50b28bf1c44f9277453"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "733f5e90edb0afa7eecc7ffb9da75c1d72da8d10f3f01396847b4574cb34fd49"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "3207b595856c213ab0374cbf298363c8b2eb70ff874b975362914a8c5ee3e1b4"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "7ac5cc8716ea6501b31f5eeefac4bc032f24aa2304daf22c2bff3111400805ee"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "213e9c0cbc5559e18bffd3c363afac9af595b8a6905bcf0622e0339dd0b64f1b"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
