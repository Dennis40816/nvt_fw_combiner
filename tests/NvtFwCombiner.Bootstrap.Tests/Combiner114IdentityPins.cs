// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Frozen;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Exact amendments to the immutable NT51925 task-base pins: tool identities and the evidence re-binding of
/// the three AB Merge routes of 2026-12-02 (NT51919, NT51929 and NT51932), and the
/// formal IC publication identity amendment of 2026-12-05, reconciled with the
/// ADR 0089 overlay declarations and the ADR 0090 optional NT51951 LDC input.
/// 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
/// The task-base fixture stays frozen.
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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f2cae43c773a564b2d9653cb8f9ed8c1b7c25e9af69a063f877c2a5c30c4c66c"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "9d483261a2d622a39a1314bebbb90076842870468f3af9546259f67cfd7fdc8c"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "5e31bfe8bcd53558b610347ea99b0a4ddcf12687bae53775e0416020b3bcbafe"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "de5a47363faf17928f3d1535c31ded5d5e77031c58eb22e14fb1cdef0d8bd73b"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8aee3fd12f693857aaaca709dc930c355d9b4db6e8a37d41a1403021bb2d8964"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "5edcff60d3effbf464682aa1e9a3e1421d968cb334d25525e91769a98b0e559e"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "28bf9628a4ed84e6ba3783fe52f1ab7edd370b1b2698b101baa39a42bffb711e"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ed663680b79b891060f289efa086c45e172c3eefc57bb4e1093466076dcc0ec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "d23b673fa19f217793800bcc9a241dcab910054f29924a875ce8ba3167a6fd96"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "415170637c696707fd1839a7fd8ed14abe00ad68033af349710ba61af5cc7448"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "48ff675f7809ab7ef4d54cbb924570aa86ac37826b67de15cf59b48c0cb2d1f9"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "b932a7a9eebc21369c79232f5faab6af041b8b39757934f605bd3aa77c534e70"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "c18f963fa89db55909d2a370591f3024609d70c49294b5d0d7c63152456c815d"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "63c02909db22696fb0bf1f18da48cd9c3719769e0f2556f45e71cac71e65abf1"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "586c32ac7a63486d3a9ce9be7296368e10d97bcc6efba2ca50bb0592089d3f94"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "266811e15b3d81d41f691fa81f2e262cc8217c765778120026750e331be80d19"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "ec1c22d399249af0bbb5bad4a48f343fbade85a284b688c551cf04e7bdc554e9"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "ba5f3f961967935a630f0142f6cf2d38cafe7dbc711bbf2fc6a1dcfff67e6c1b"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c60a96998b9ef908b217f73f37c2500c8e232f68af6a713fe3adf9b497a94f76"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "88581db06fc00cb2254b21d1738d3e7da82d16e3ac038bd30971b209cab0d64d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "fbbec43ffb22dc5e27e46f1a4aaed43d8b778b2009858493b28e13486e6070ec"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "18f4f3fb44d470324e0147d8e20e7d5872e6da747180650dadde9073194e39a3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "54f3400c00e10ed91f277e57c3108c35f9fb3a512d7e3012dd5b286f7fcdb5fc"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "4899861b8e04a0c86cac169d31585699cd6c6f22aff70cbf072572a69ffbe521"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "672267ad1b2211d5c1cfe121254076a7405cb2818e7d8085624aac6c3647f091"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a5ecbc19f0705b9a3191f3f3669590c10dcc1e43534cee01fdabe64f876521c8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "db2f25c43e5c890be2dbcdf64178d1324f54489aa9bc73d5e017d18d5395e6f4"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "e38b31d1ca876217cb6c8ef57e36800c097a5121532dd6f09d932935934b61ba"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "85520746028eefd55a537a02d0694e44446e5a038e250d8c8ed93d487898fa3d"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c847412ecabd5ed5c145a6d6f8826d12de3643ea2db9c1c948f784dbf2d6e381"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "920a537fbd8eeb7063e07bb91129f6379956e591605a36dfc25495cfc2465985"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "bcd65399391549cc3fd87951ccfc9fee9a94def8c249aa0c9efbbe0770ac0dd2"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "6f6f27a7f410d5aa6a6c6cb25afc422fd57d47c756fe9a9fe2fad1e4646be6a6"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "a4f6eab573322f793f4238cdc1fa0157e714861d2f134f57e167316e8ee8852b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "5f4b00c4f7a1b2a5adc831a0f7830a2463f25297c14d1c3174c3cd5753bf2a9c"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a440c1aef633261d442c67af1c3224d8667d22aad20c5db8cab85eb2abfc3eee"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "ae89673f5dd28ede2593ce38b9fbf3e0744915efea69e90389110f66bf605320"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4d71218f6034b518e34b009a5dbe9c78ecd4fff4543e1daec217b0f5672c836f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "521e252d47794fba01290f9e6dd5e666d1a3b9c15c8e2a63dfb2574f488ad2e6"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "d06d71ad02cb232b005866357033d4a77ae8abb09348ecf8ae6c97820043b743"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "ef9b398bb1ece110e0fb6ccb79ee57cff74f84b4ea220abf15bd65dedd4bfac8"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "4f6df6e4576318a511476961df982650417a93586d976f5eeb7b63eb3102b3ed"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "244e987dce2e46bb176e0e9c1015c5ffab5625948133a1daf16101ab7fbf04bf"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "c99c384307848557a78ddcc965af8988654043161cd67c87b22f6c0d10e5b99a"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "68d377bbd8a2c569081118364b4472b22d71ac534b12e4d96245e6a7c4148d23"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "eb051fa5f5bdaf9d63cb1f296a08fd3d40865ba9a209a07c64cadccec1ab8029"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "a329e3eceb69e5a2b72bdde1d958836a3087778cc5092cf2807279040223d96e"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "26a56157e2e06437d88c7fa8cf712b976c19679d089bd50d2b2c75dd299d1e87"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "58e5054e313fbb59832c35ad2dc32bd7fd531eae853c809d39287e0ccc4eaae0"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "9c1c48e89ffdb42fb8711d133348b64f975b5319fdda9c7303de69c87db05864"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9688beef0766fc1c6eb07a99cb650da4233a9de11382e28afebb368c44678fa1"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "ed92f86477bcadef5ca990b9b8da6ff7a7935826aafa14cb6cd94466cb064c7b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "89664306cd22cb0fedcb86e026502badda46352645553cd72a1dfa2d86ba8b15"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "16601d24adb456149f5b2fcca49019a40215b1604a2569ccdf11dbcdfb5dce28"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "a51468aab5c9166e3ea9a5bf6258cbf3fcb19ef800341d501167dbbaa7026639"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "dd69b2e6d6384d06414a01b52ebf2433fc5316abbb7a69d8c6ad24fdfa80a769"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "28dcb2a13ad07ec11cb91d312abafb18844f4dd9c81dd7a0de0ad7205eb528a5"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "5c7b1798fe04cc1b1c99350f9905c6a246f7b221d84633122ca733bd45bf9ee3"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "bbfd3c12bdfbae567f8d7c40e53b1540944b89df044453e2a0cbf91132662d1d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "35e118a347be95125fe1392cfe27016ed905c347826f312873abcf13814cb665"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "f2283653fe36ada06e936756aa2d9dc374d42243fdd8d07be785a41d4de6edfd"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "c4f437690c424b20b2982bba9a129456fe456f0781bdf71c68b063d6f6c2f3a1"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "a0307d525c0a01fb46b91e011251a311a6575a1c3027ab3d2bfb3c24ad6dc7f6"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "9a8ddc113beeaa1899c92c48f2f8da90a9054d005e5a332e170a5dd77f6a69c6"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "11733765462d0546865246913a84f67b0eb4126f434eeb011cd129c84a83fcef"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "cf7bc23c26d08ccb90bbb1c273aca1288a424abaa871c86b95b45f6aa0e7edcc"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "12e95216cab3221acc94b33b9bca2fb89c3d7137706485ab0bd86fd4091c3d05"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4f7015e7ab0679eed75c7aa1d87e497f06b453b106a11b16547ffb42eabdb328"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "e85f213db58da779e16804e8e11a6ea45499588bddcdf28fcd4576bc538e468c"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "bb88148d6dfd0615f68ec8039ec3b00ea864d149333c8145c71637a5b8151256"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "fef76fc9d1cc81dabd14670b9baec4ec292b2669987ce5bf91ee091d2342050b"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "c79fc60a075c3270435cff6e486595bc6dba2d7f8fdc8249813953732082d0e7"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "68c7cdbe29904a7daf6a7276d420a56e0c78e0571d7ca9744a020ee54a77d26f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "51283feeaa59169ab45bfea9628c931e6c63bf375fd23c5dd705bab929558f45"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "24515327e4469dc148f79f9a32c2def344ab24c3bb86d5dcff89fe9b06abcce9"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "94fb75d8c5cbeb45fef6b5db4232ea23c5dcfeba3c314eed23cbc93da020aef4"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "c4cad9bb85931d6b934fd0659a1bc9851d4da967727e36993c5516528ff58f56"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "9ee7b07a0563a4c0145e8723a7ee31037271748ad0d3f15947842b8078e3948e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "7d6940e98adb6414df64c8c91ac29d77d8f7c8658fd1869a03c68297f8cd1f68"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "d792609184101c1acd0354f0227d0b9fd995ab4660dc1c4a81055cd31ea034cb"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "a0fcfa7b53afce52bce7d882ac79a647a29ff1c2e6edc7953d887fe23758f1b1"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "82ba44d4974e92e02ac3a8e5e5b2a6f73bf60c8abc10cea74261b62f5fed70ae"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "18d5333b1def6feb979dfdd821700979833881b42dde5a524280bdaadd3f46dd"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "9e5150db73e4eb5db651e0f3702b94aa979999bfaa8700d14fe514f978d57871"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "9235b312ff940a49606ec787474009bfedfebb0132da18e7b083cfd2e6e6c969"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
