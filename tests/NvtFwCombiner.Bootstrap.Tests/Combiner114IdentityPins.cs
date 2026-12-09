// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input. The task-base fixture stays frozen.
/// </summary>
internal static class Combiner114IdentityPins
{
    internal static FrozenDictionary<string, string> BundleRows { get; } = CreateBundleRows();

    private static FrozenDictionary<string, string> CreateBundleRows()
    {
        (string Key, string Sha256)[] rows =
        [
            ("nt51917-ctrlram-replace-alias-candidate", "104120090a3f789344d88da26796be144bffd3013edbde7715c748f5ad95ed5f"),
            ("nt51923-ctrlram-replace-candidate", "73174b6fc1268ccac61c3fa0c6d48d6c42689ca4a62fd116fc6dfd81db677717"),
            ("nt51926-ctrlram-replace-candidate", "a5e095523fcb5cc24a23d10054d5053cf772f2b854239e07c549a799ef74f12c"),
            ("nt51927-ctrlram-replace-candidate", "907a36fb672f252b1dd8fba3781aa0471cea169a88dfb1717f7253bb0616ed70"),
            ("nt51928-ctrlram-replace-candidate", "1d95f857dbfd31c3672c0573f8b0e25d9e207b30eaef8ce599153d4ce264c139"),
            ("nt51929-ctrlram-replace-candidate", "5b42fef1406d65ae61b3d84894a710b6bf8aff9b9fb89f0ee9e13fef55abddb9"),
            ("nt51932-ctrlram-replace-candidate", "d0e3792ee626f7bb164dc9cb216e0e4b231091858d8895b0d8a589057b3a95a5"),
            ("nt51950-ab-merge", "6e0f7f03bd0cb8634922998d6e19cd163ec8ce9c8758aa80b7d094792a5c122d"),
            ("nt51950-ctrlram-replace-candidate", "8cd807d737c031b3001835b1a7fd2e52fab4e75703b3a9f888f93aeb3128d0b8"),
            ("nt51951-ctrlram-replace-candidate", "8c1a829b82c9e308e80ed6e67e149e68920cdd037f796009d20dce1f38730ac4"),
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "a661eed7e8de4777603606d5ca2f60f1e1cc979945292fa8626c2d8542b62ab7"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "76344d3db01251249fbb4ff3cee8d925cadc4e1a1b3eb477e1a0573ba7a4bbea"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "b04491d260f73f6d8ef731282284c28d9015d4fab50be581df3a963baaa2bd69"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "77ee77487aa04e89d815c1f856abde15a93b6ff9ef59b737cbfab9d2d0c3277e"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5ed58f6ae9f359b97241d83c12e1a4b2d909aec8dd0281cc8e8242603743da9b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "99107ade8e28066663210b29220c43dc68924dd526500a540bc93f36c67e43b8"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "28bf9628a4ed84e6ba3783fe52f1ab7edd370b1b2698b101baa39a42bffb711e"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ed663680b79b891060f289efa086c45e172c3eefc57bb4e1093466076dcc0ec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "de0bb98071a45382e8bd5e4d7f8c40079ea1c3c647980027724bf8f58a3fc3be"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7dd9b7fa22a48439cd3a038ea2cfa2bba1dc6c2b34f16d6bd8b9cb5e2163398e"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "4792b0d21e1e2a3776f4845ead385c03c2844a3cd2282dcf3239e5ab6d6b89f2"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "3dd356765e22aeb66d4d6072b33fbf27980525d4fb592c0a716502eb9aa66da9"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "c16efde2b31d27b35e746792efefe0d0ea2312120ea670e093b267ef1e4cb8f2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "8dbdf901db094131cb0fc8d9ff5141ccfec8a1e6bd00da6d4392058629b44533"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "b0bf25940897c8a0a7e630ec3a34d4c87586a40be8141a459205fd924eddfd60"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "1efda8e19acdb06ce61cb3fbd88d5f20215081ebb02c4c86dada4c70d01e8b47"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "78122e5ef43a478883d5487e8fce8119977440218a9feb50cb7f257e05210daa"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "ba5f3f961967935a630f0142f6cf2d38cafe7dbc711bbf2fc6a1dcfff67e6c1b"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c60a96998b9ef908b217f73f37c2500c8e232f68af6a713fe3adf9b497a94f76"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "05648ed89eeed38cb95129d1fa9f9a34ffa9f8431d1216477d418205f5f6da93"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "509e472ef2676bcc5b3b908fa7b7e997f4903ce9592bb08c06c44ac3bcbdcda8"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2c6890d519004c4f9814152bbf3e4184416c0f2a6a2dd02b351f407fa1c1d73e"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "dafd30566a9f7e8b14d24c06bbef03cbff74220e14a06f49c7c8e92f06797987"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "dd73487ae59e5aab8f5f59f7f226bbf9e5171a983b7692f19e0c4abb192e3b6e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "923e0641eb8f720bd1fdf10568836419b37942e510aa3a4ffcfbc591b5c2fde0"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "d93cfd833f20552d3f02534a29bee456d12bdd986081658f728d72ec543e3df8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "d78b25074b775a64db56e5a787958f2fdffb2e85275406b095fe739ff3e4b5c3"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "e38b31d1ca876217cb6c8ef57e36800c097a5121532dd6f09d932935934b61ba"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "85520746028eefd55a537a02d0694e44446e5a038e250d8c8ed93d487898fa3d"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c847412ecabd5ed5c145a6d6f8826d12de3643ea2db9c1c948f784dbf2d6e381"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "0cb1004b691084592a2be195c7f2cfd43f88919ff7b1088cfce1a73838669beb"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2bf3204473f1a9808ac7416e65f48ba0b87a0ac5e68a78b738da4a872ce3f203"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "b0aa17ecb12805a9149cc876a52818665c8ea973220a81c11d562812437ba042"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "2e370556dd496400e2f367b73f4aa3aa351423ab89fb7d99b0d3025bdf659da5"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "a23d8ca78d2667872d39e0735885b83bf480b7ed1cac03a4053d2c61c05c4de8"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "8b9cac4c913404b8b13cbc099c8e2ccc1fae3840f7545ee2a074499c66e56e6f"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "ae89673f5dd28ede2593ce38b9fbf3e0744915efea69e90389110f66bf605320"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4d71218f6034b518e34b009a5dbe9c78ecd4fff4543e1daec217b0f5672c836f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "9e9a55cf0e63ca1fdbeeba99e34e69866ad089606162e1bf22b4c66feeb455cf"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "6182b68f1674ce5386cb662487d15d9f0f761e9447569d4078f94f0f5c317506"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "3f6b57366974db1f537677d0543459e694d50c73c33a46b7bf916a307cabc796"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "822dd59ff6449551cedad3c24450fc75d0e882e00054a72c3e99405d5f753336"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "c21e1b3747a29bfa14376039bd7497266e43ed738f8d1cbf3db311e206d4f321"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "72f37589ff9121084226e0266d6c32cfc0dd531bfb75425d2d63c32b4e73c2ec"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "68d377bbd8a2c569081118364b4472b22d71ac534b12e4d96245e6a7c4148d23"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "eb051fa5f5bdaf9d63cb1f296a08fd3d40865ba9a209a07c64cadccec1ab8029"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "a697306df7833bdabef0375fbdcfa3b2b20967b63d8cecdfbc2fff4d81ef3ad7"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "1cd159e1f50d338e5e59d06dc6fdc953200bea8c18ec301d240929670b89f2ba"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "1c272c75098bf6895e7d492a7bc9f0f612b2a2f16f545ef04f9bb637100f6193"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "6d1092b0bbc070dbb01a62fad2ea694acd89de9bab236827c80b24856139ff9a"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "8be157f52e4abd53341bd6e438cdbdb239b7f3dc83f79a8dc18af425baa17a20"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "a0822e9c0590ddfb814b58004581c78e6aa8b6c8c1ccf23dc00f214a098b007b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "5b2641ee10ee72ca636eb4e58934bd1d8e558935d516b3ac8d8ffe8630fa6e34"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "53b718366e65ef99f4d97492139c3def3c8ed52aacce7e4e2dc3de93df488398"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "6c8947f2718ac93c3e65ae70057fc785bd71686fe073156d03a207802faf34a3"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "345f93fae0befbe5a045ae1a92bad92b830c7572fc0ebaa42a2621de60caa02a"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "a1ed6e3060b7d3705a9fce17a7f4c6ec2b21e478f9717aaf859170203dba7342"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "2e45b7b98b9614f2311f9089fd75f12c4fcfc13c0730ea64ccc2e6228b3a9735"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "2460df1459c4d19dda60ee6b36353a04199832e80a5c91bee3dd8a5cd9a9387a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "5b62faa4677ca52b87bcbd8d9a5da07292208d0b214be0d4bfc44fe630737969"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "dfd11b8ede9226390c8cebca6be83fb045e235f87394dc1e7e823cee7229f600"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "b35ff4508e05db9876056e75bd86002ee7bbf2a710ac6b442e72d0a77e6d7c08"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "0cd2fde7a255c002365b31a86e7a8917d12caecb7b51274c9b65ffd0bfec0789"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "f014dfff45f23fdd7236f1bd395fb9ef69f4ed88cab8d60e62653284fb5169a8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "d9919f787b9e094108dc12c3ad6c4e0b9295f599fbe7c6d06809eb0fdafe55cf"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "372112203175a24d0b4021a9b363f9e139f058f737b4ce7cb6f65cea48963074"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "fedf2d64c6b7f98e52408aaddb9dab676410439a99f633ed20138cd1b549fc6c"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "5dd0ada1355cb4ff8a3662507fe72293ea867d4ad5e07ef6e500b3c95db90208"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "de42d4f6f4f39d0101aac2d2e79d1f1827b6c65cf1477d5e1825a89b32ef131e"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "ff8d7ec311f8cfe8fdd24162b3e4f8f5edebee5aaaac593f13e711c5f1868f11"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "2b70945b85dab3afab121496ab40c633ac774dc47a7e32a7b8dbc7b926f796bb"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "7f032b43302e273d7ab61f4b79aef630c82a34bcac3b8d08e4f25c51bb8bb4a4"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "2aeef20fd78a65cab9d9aee43a5501c075767e3eaf5898adbbcb7480f0b2c92a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "4ac53bf237a732c471a15aaae3d1500bc7c23a58203f82db134db77dbbfe18bf"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "d69037f89390549fbc75ecbdaad6e0c7ece3f8100ca1406e998ad287fdb2314d"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "28ac809f347daf1f6632e5ed68d7474538f367cb18380755aa7642091eec55ed"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "04ad949902a6465962d03c63acca1fafd010cf27d2ccae2f883102a6bcf189e7"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "e71b0795c83fa64e7cb1baf788c9f5a79c82190ee46e457999f3b193383033bd"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "fb072f6b6d8aac756a7e39f4aedbbd568f24165eea647cec7f62352227e5bc96"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "3c416cf80d6b8f66a2096ef37f62d8740ffe0485d9fa2c547f3aa5d851097088"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "b2fd0e435f50631ac69fcd1fe3c2f2b0d0f6da357eccbff6d5c1e06ce293cbbb"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "0b6c086eff5873923fd1018522dd926efd17512a6dc0feb73f3537b05b88e48f"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "d1836bf432b8ea35ac9f233aba1a4ef9aad6f889c5166c22d9a4d058795b4386"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "4b4467655fb68f52fa0a2bb7e51f8b74d5572d61073620102d513e12fed37e44"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "1a5c8dcd00410b5cd3d73d195991c2458125eab0b88d326948bc65d8afd8c54d"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
