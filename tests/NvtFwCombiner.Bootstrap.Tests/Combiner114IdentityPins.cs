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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "16b601b260f25a77a3f18a5a3fdd2b986dae4f48d0ee4a52cbb84414e73007c1"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "5ef43640197baecc73597a91ee1eeee2df6ccfd8f867b9d82191843d14a571a7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "ea1c565d09b349bdaaa5bc50c3f94e7f80493dcbe57234bcf5eca7a67a373d33"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "af8249d65d29f9515d60d3070293b44e9ea1545e675876f75e9fb7d060c03a6d"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "ccd9384d5284b7881d280d63854f6c0f5f5fb84b7aeffc40365f299468258768"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "671cd6bf23fbf032bf8f1ca56469c17f375d6b20c68f92b1657fe04080467ac3"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "04a0ac2cc3dba60d548e9842cd94822ffb8535318486e1b2f847368424c0bd41"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "74f3bcd3d23524c887a68fad4304d299faefa032875e8329d87727e7ec4facf4"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "645445c1d16b14bffe115fe099d2dc9003c557e95819dbaf724fe361c22e57f6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "f876fd139796eecc41890c4dec49969b4425cd2d631644ddd8193cfee4ad4385"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "920be375849ec56f2106527fe96655ff7c0f5508dc825c2f01d3910d718b237c"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "e89ec4f409a2ddbbb6616a0d983006f582fac4fddebca63e89623a71093c75ce"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "770cea29bb9f07c045eed0d5d981435d08f87b8f50a28bb98dc074d36414e76a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "31ca223027ab0c196a5d298c9b4d4ddb55b6a0c1d20e00ce31322e23c58beff0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "dd0745af3928f9570b56fa7904cd2dd14a7a3539a41bb048ed1b3a3b02cabb0c"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "46c32bce9a6367823710cb09af269b1aab875bf5d68cfc2c360ee33f50e6307a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "13c2b6e11da65d381500a61809cd7fb900c9b09cb11f7258789b811e2bdf7461"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f6e97cad7e42c61c18fb319540a9d903155835975e311d5c3bf4bdef421dc064"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c3c805752f318b1e952c64b139ec7308694bdc16ed74ddac40f67b6161ab2257"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "821b3816583e120f07137a20be6338392216f4bb8c575b44fbaa4225492a79f9"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "bd0b24158559b9e307f2a891bf377a2740e3834f8d68b0f18ce8ff9ea1f78684"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "863213ad0a92bc5da7a4547d00cd5bca5fbb6c022a3bda5520c51e5b9c179b5f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "b39244d10998cdbee1e5b43d0850f627d0fed4c66cc52ddd07bfbfaedb64e3d7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "5c482967d592629d7c8f1ef4454e42d455fb11f2a443ceddfa0775dfc2a05170"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "2f126a83054a5d1756d677b2bf1561cd25b8d9bf376c4ec633eb7225a547df03"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "d2756b1704dd5f6cdb767abef510477020926e6789228d1d241029f71cddff94"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "e402304169ff932bd6b6fec50773dd19fdaae6c496fab219a0b8b7e212638b93"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "9b879fac1a5d5b1e08de389ec26a0377de4f3f439656c2bd4b179e974d25cb51"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "47eb83a6ee0eeaf06087333e5b9f37c545212a66296b872a7229cfb09c177c43"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a324ecb3ab300207579c69750d47c9065ffcb875196ba362ca69dd23f76a1246"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "f4eac94eac8e7c60b550c1b998bc480a851aa2955bc8082f62579d58f3515325"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "20264188bc2b5727850cfae2bd14cd1d6c7362de74c39a0008d9854c06762469"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "97d87fba8b761d81b5db7c59ddd621bd844ffa0a65945167f8ed604c25f003c2"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "63eea9b104d2e24df12d5aeb960ff389e7092d7a06868b20d29ef8cc0220ba67"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "5975d6787bee5fbc0eea1ab58ed045f58f852274e2f2879145bb9bad3da6d571"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "6b42855afa05e9c648b372c4d73556221f144ad706e215a3fda246d79e288408"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "b8a3cfbd0a62ef7c43f2ece4a822e0b81ebbd5b91c04d3a1d017c869757d9aa7"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "de472bd99dd479cb168a538e46e73846b00fcbdd4ea1c35403ea7bbf12226263"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b71f55989ee729f0bae3b7ccb6fe155bfbf192170b1fd4569a6c1ba8dabbe2eb"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "cd806bd7b1856463375fcefbbace05972523fe02bd9423fe5f9680ff748e0041"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "444b6e7a09fea46810be0c004d14ea0a6c996d745d5d31fd7a8b803bf938deab"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "0c35a8661d216cf8422ed6104417b6150a4a474fb601bf9624e1f26a4f2f5dd2"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "41de128def99e809f0a9c44f282f4fbace1a123de54c24b71ee36b58983dd677"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "f2dce496449e7e0f47c2f5259e768049a3e50a81b97cde7238311d4e61211c85"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "bb0a2531d7e345733e5815e8fca2645d4129b00735f3610a6d4b6dbc27797f7b"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "937015857eb69e26f7701b95748106fba79bf1a93433686a0ec27e6c8f4430b7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "7b44fa7578b0e7689c1ab3bf0b675b6e0a406f09332dc9e384de609c76287e0d"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "a7706e12a8f0f5a67fab29e62feab9a5c6fa8b98ebe00c2763cf3c74f12fa5a6"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "eb8bae0b1b347c3c0efb987dbe74abc469d86067fdf4203020d96b16c0cb12e1"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "ccd92ec41c0801bc5d08a43e7c5708ed12b4727ee84fd6098d51fa00e29080ce"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "229f2b972981deeac0c86d5b0c6f3ae8c6e9bef227f4ce30059594cca4932377"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "1898fc24f3288cac41154407911ccf239e0c103e7822a3c32ee88601fc88c93c"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "1604e0449345f36c1bd1afa2ca18e8847d951f85de864b991f6663c05cc15739"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "79fa215a5deebab5b1d30fd60b9a02bf74084a3e6037b738d0c724dc96a6e32a"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "272f59b7b0d796e78246d1b7dace9513ee133852e0e8b3982b27ec0c96a37cb8"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "28b4d5ec582c8c502a7ee18864b6dc3a9e89671f94f15766a5a7cce17dc98b08"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "e3f43752bdfe159618dbd3027ff34e2eafdab1f6954379ac068abd3e3d852c97"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "3a5aeebdb0a95bcfd598177178e34724ea183ed590ff2857ba3af6542f547c7d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "52aef1812850f31f32972e8deac44205670d6a347d124995f65812311aee5d7b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "7177a8db87d73f0c561dbd1316ff2e60f4ae8a89d456d80fdd3db73aa29e7dfa"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "ceaec9ef67c1f0928aa3e8f788fd4f14ce08df5844b5a7b97d169af85830e4ba"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "7ff2a9b552ee428858ecc7e10e01f26d746daa5259fdbde2efeefa675c4e21d8"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "6df19e286266356fb183baa412d571dfae3e6c2f458335bf47795f0a55ff4e72"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "f2e96d98f77b4508b89400ee6f0605b0aaa0548d9aab61b9874b408ad0f99ca2"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "1f193a592997d35756eba25ac60fe4fe0bdf9e9b2038d62fde4d5365a626aceb"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "624ad10a8b40610694098fd458ef0ec4d4261fc1061bbc6761cc335c06ff079f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "fd99cd6034302518c2b4cb5e9e30b00f21fb58909ed63983d8b514f94f5ef907"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "181178c94ec20358e98803c8d22422e29a4c88f920e461872c235d7f49d53ce0"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "8ba415a081de355a030fa7a4270c7b6f1e4b4b3d6a892162754cf2c3ac618657"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "f3c5d3202775cb50da7440aa4cc577416899498780e2c638d8d3391015478561"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "23a91f82de1533101bd7ad06d59b57d5f732c51acf825ffb2af59324760905d2"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "87517b90369ebab792e12b45de614d4e510f3acd77b18231271fc31e8086e818"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "1fc2fa92a5b1d6831273b3c5000b0d4b41e2e212ca3d30e399367ecc83c45210"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "51b3dbeba152abfb02f5b29d6ad898a64d3bb9b9f2688d58662ebbe7ea214a80"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "b3a020ad52f2e23589f5bd1cc82d90d1b3984bdd97375174fb031f66e88a7abd"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "7d1d128cf742961d74442213208058bdaf3400e00d17b9c0ff6191f50b618128"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "27b65ada1f94b2638e70d9244ad17cddbc1527ae91e3043b1a3d9a60fa25e8c9"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "4968c8c56ead63e7d8b11b8cf95ac3b5ec109398d5492b7f2957859e6ca37552"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "f1eaa79e17633e82730f80cf0bfd4c4e87d71c88df2a90bfa6792aeb622e4432"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "9c943643693a79d1b0420aef1ee01b866d00f2f51943bfb8e38df3c57597aba6"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "1f1dcca08a63c5608a75a4b64e2ff4edf91a35f824cbe9eabe6ce27f0659d6cd"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "17a7b6bfac7418c5dbe627f9e91530a1afdec123876f729171f6fb37e355397b"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "91374b97e421a16eb85a436bebd15f57aafd591bf5620773f8608ad6f6e75f47"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
