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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "2c6d8c3337ecef750f04926c5aad53c216ca5685f67a87f22ac083b394410bd0"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "f20501950ef8cd7ea2b24494edc757294a1b554fc136c3097dba892091a4d7c0"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "15c937f8bc39ef5f24cd41810b9642807dc5be48cb690d89a7d48f327bbad975"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3e1f06fdafb1766ba12922ac7cde9754f6c3ab74b99218cb4c8d1f181908028c"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d6d12c586d4b0d9b2fec17c4dc4a242ba6dc2461c48ff081b0fc84ec9f3e46a6"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "19b917a5bc044a00d73b92e823fb8a0d80a06a913715ffb01700a1dd6626264b"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "28bf9628a4ed84e6ba3783fe52f1ab7edd370b1b2698b101baa39a42bffb711e"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "5ed663680b79b891060f289efa086c45e172c3eefc57bb4e1093466076dcc0ec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "d23b673fa19f217793800bcc9a241dcab910054f29924a875ce8ba3167a6fd96"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "8346825e60a9111844a58cee16c95ea3a06f46f804ec97d6d9464e998253522c"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "e6f342b024418289a3a7d5dc153821348e1f75c2cfaf100511dad878635916bf"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "b932a7a9eebc21369c79232f5faab6af041b8b39757934f605bd3aa77c534e70"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "c18f963fa89db55909d2a370591f3024609d70c49294b5d0d7c63152456c815d"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "0fd1a178cf4298aa2c07890818fc031ce27c10456ae9178f6778f188a75da627"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "db21d02ecceb9f1ab7c2ca3c5ceb754c98652918fe0e8aade981e73c6c8052d3"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "f1a8dc1b68991a92d648def059c5efa6c42a61c29ac5ea906128d7e97ab3dea1"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "2a6cb011cabaf3880e819b1aa9b8afbd311cfe9f54299633b5a2f7ff9641a6f4"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "ba5f3f961967935a630f0142f6cf2d38cafe7dbc711bbf2fc6a1dcfff67e6c1b"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "c60a96998b9ef908b217f73f37c2500c8e232f68af6a713fe3adf9b497a94f76"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "7fe53b762907ca51010edff8304b007a02f3430e06f065a8fcfd1f028c203ed7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "25db95fa1d7558a75e0b87a843ddb021271af2e14ed5b584da631d2e34e85919"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "1f396d1f7eaed6d0268efc0913c489e22fd18ae57225eeabdf52cfc152ef6455"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "aa715e557c9f242fb7345c98eb5a568b0864a08c6c07a7f0596bb182d43d414b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "cae74fdced8a40aabaa5585985ed8147e2c8c8c2faed50fd891a3648e25a6cd7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "3ca7ba1894ac045387498ac0517e9a3dc2bded34b34d34722714ef84671dd933"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "52ad049312f1be3225d86e6042dcc62ed8361d72db8394ae96518e1edebd0d2b"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "7959eace132607dee2e3e55a11ec2ee4a0473f4743613049953f3ea151415baa"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "e38b31d1ca876217cb6c8ef57e36800c097a5121532dd6f09d932935934b61ba"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "85520746028eefd55a537a02d0694e44446e5a038e250d8c8ed93d487898fa3d"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "c847412ecabd5ed5c145a6d6f8826d12de3643ea2db9c1c948f784dbf2d6e381"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "af15af1c65d414eb1a16dd3fd5fdef3970395e1529695f906a243cb03e682911"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2b39d1b96996b84563ce018c5970a85e22f9a1004111003b2b3d955744836168"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "cf134230c00b73f1974717b51ca95f2a836c4856a7763a4f1713110db17bee20"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "52284cd14b654cd25ed44ab42a5a9d879f5e48189d7afa223e47224356083986"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "42526bf579b37d86630bb041fd742d45f86f48be804224f435339556b504a81b"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "2b750314ab440610660d430349d8e311d8d09e3f04720a4af2e79842ce75f98c"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "ae89673f5dd28ede2593ce38b9fbf3e0744915efea69e90389110f66bf605320"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4d71218f6034b518e34b009a5dbe9c78ecd4fff4543e1daec217b0f5672c836f"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "1df52f356c12683e6085ea3411518baeb0c700eae930ffcaed69a7d42f0644e6"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "c3bb24fa963bce35cab41fa05fecaed5465ad7d5dcce31d7ebfdd4c7c5eb6687"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "65f1a99ba5a1add1c2731288c143c72af6b29cceff472c639e9d2d736b50d725"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "b189b68a31f5dc7e5d4afde0aa750120e906b5b602a8e69d9ac16dc580a2b20d"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "958b2b3749a777f3c19d007f35c2359c613701a4a134593b732d0a80737a180f"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "82f01c03519db6508fe4b27970398e30657f71f27d8ffc88792c2322a97c93df"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "68d377bbd8a2c569081118364b4472b22d71ac534b12e4d96245e6a7c4148d23"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "eb051fa5f5bdaf9d63cb1f296a08fd3d40865ba9a209a07c64cadccec1ab8029"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "a329e3eceb69e5a2b72bdde1d958836a3087778cc5092cf2807279040223d96e"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "cf87eabb382abaf37abceba9a7c1591bd795c472859e8d42fe3477b4552ce91f"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "a899d44f614b3996a8a729c89a8079495d1995c3abf82baec2369a3f3a339f38"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "e1df3812cb516a6963f46d42f69520b54c7282e0b3b7261820793f1196c39dfb"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "9688beef0766fc1c6eb07a99cb650da4233a9de11382e28afebb368c44678fa1"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "ed92f86477bcadef5ca990b9b8da6ff7a7935826aafa14cb6cd94466cb064c7b"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "89664306cd22cb0fedcb86e026502badda46352645553cd72a1dfa2d86ba8b15"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "db0ab5879d7c7feabec909921f1d8bc296cfb48b4b15a7723ae86f5f090988c1"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "ddb2c176d2ff5f07321b4aa9bca38a571babd65642836d9dc80d5d68ba3c3d05"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "dd69b2e6d6384d06414a01b52ebf2433fc5316abbb7a69d8c6ad24fdfa80a769"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "28dcb2a13ad07ec11cb91d312abafb18844f4dd9c81dd7a0de0ad7205eb528a5"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "5c7b1798fe04cc1b1c99350f9905c6a246f7b221d84633122ca733bd45bf9ee3"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "bbfd3c12bdfbae567f8d7c40e53b1540944b89df044453e2a0cbf91132662d1d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "0ff41621d1ef167af1bdbfa091d2a65388c4b06001da953db135184d9e522f54"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "86a30fccdae5e2e3c1e5b541d1c44b4f432701f8dce6b821f5af021386b2678d"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "26b0afe059e00165da5d0c2e74b4463d428fe16d38b25a59e2f17b898a963eb0"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "7c2218f8b9ee384988170398e405ce8ada99cf463a51ba55b3d7b908e61a583e"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "9a8ddc113beeaa1899c92c48f2f8da90a9054d005e5a332e170a5dd77f6a69c6"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "11733765462d0546865246913a84f67b0eb4126f434eeb011cd129c84a83fcef"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "cf7bc23c26d08ccb90bbb1c273aca1288a424abaa871c86b95b45f6aa0e7edcc"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "12e95216cab3221acc94b33b9bca2fb89c3d7137706485ab0bd86fd4091c3d05"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4f7015e7ab0679eed75c7aa1d87e497f06b453b106a11b16547ffb42eabdb328"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "8f4d68631092d6a3f1876a46b39cae48f5ca8a675ec3bab95fac340217bfa462"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "3ecaf3f26bf9c55d9d1adf1fb179242adc3bb5897f9a8570cc1e7f554c4f5dd0"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "8d2ad9f132ec3c634442215cb2f14120fcec0666ceeb9fbc8fcb749ceea15e74"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "dba781ddafe46d7093b1b0ed4e505fea70892bbf4487d9b5372c43dbc417f6b5"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "68c7cdbe29904a7daf6a7276d420a56e0c78e0571d7ca9744a020ee54a77d26f"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "51283feeaa59169ab45bfea9628c931e6c63bf375fd23c5dd705bab929558f45"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "24515327e4469dc148f79f9a32c2def344ab24c3bb86d5dcff89fe9b06abcce9"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "94fb75d8c5cbeb45fef6b5db4232ea23c5dcfeba3c314eed23cbc93da020aef4"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "971e1421e654242932b731690e5abab1f570f1c8a7ea42dbd98781119aa71376"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "39793a8fe9e4f0ba7dd9e09f08e467530e00e55a3034a7246859d86ba99dbc7d"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "7620bf61c8830ff97a3af97ebe9f8ec6c0e7e22aa24cd316052921eedd235495"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "9f798f7ccabb58302f36ed75fe1fb64b213692bbf55454d8ed08384e897c669a"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "1631eb0904e83896d8d457d3d2e5df35b1893efdea0a50404cfe6c5de93dce94"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "4cf87340844eecaf08abc01b5a397eba94a6ce7b4b0312622514dee4a276752a"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "e879f7d4be1f0dea34188ed0613872d6d9aadca9b4d2aae5ad68a38de25ad833"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "6f829100e6336789697e5352e325e778fa1b97c00c209c4f0bbec273318bb57e"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "61fb75ea5d445a751718710dd2da753299d16e9ec2d7fc06e1213551cd6da4cc"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
