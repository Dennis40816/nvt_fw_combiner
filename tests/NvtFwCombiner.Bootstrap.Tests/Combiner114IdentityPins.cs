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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "22048a1a3b936c4aa2d8a36c8266df928f8b84fd812fe011489a6dd31039d697"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "b17e7d73a745c010eb91261153167758c8afdf25d627b6c97ebbcc5717b44ac7"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "049e912883007a626a170bfa2f2e08277a134ed38a353d34bd78a6d8eaa2d24d"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3a0a64bed507c2644acfbb8372f334df3aecaa6bd1a67226b55c9de5d9beb9c8"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0adcc64314d19d83e99f0f28b4a69a424aae847b593964cdb85b8ea6a35eaf37"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "f3689d012807b8b6cc848f917d72a3e6777b8bb00348e157877c1ee998e86f60"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "60db28f7af393f9bcf8b0189073aba65fa9fb2cbfe61295c73832ed13e6725ba"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "933fb81b720728f6b08fb20346d138111cffa155beb55b12671b900390c8b0fd"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "a12f6ba428da5b562b1043eafb19cd51f142fd69ac47e8cf3856b6dc5a914f3e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "5d40be64e3ea2de8355b5a3da4c51b3c89ffdbb61d2d92504b1f883966319f38"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "6d362ac549a19009ff610f8118f9b6661db127c55b4fa8d1d4d9efccb197c1ef"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "7f639ad671465d34f37a5b0bd5c3567e98fd8b0258c670dbf5360b61f4cf397c"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "aa7e3b55f8132c03d7341ef8b7cfcdf568bc7219a47628274f9e801eb4530841"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "df5f8fbedc6c8202d9eb3781142d77c35e05d15aa11407b86f7ec66aa768d43a"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "d6a2c01f217b22712897292d486005af4c2a69eec446866f79fb706d3f1bb310"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "88511946298cea3b362ef440cf1adfa32ea623abaf0c919ae0c520098e998eeb"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "0e1a5bc4a7852a03edd69d1876fb27fe8f907cb3e774290578c8529490b0fdf9"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "16ebe787a39fa0b23c5ef87a93ed5178803f2529b81289fe48feb93762122ec6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "24553bdd8cfd207b08bbaa2f30ee68e55da9b8ed289356e1ada02637e27a8dc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "c2023c94f870e51503c5b14e5e5f827c9d4f810db80b8c94c8a1d61bf2b87ecd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "ac4ad1da7663a01d2478bfb357d3de52dc0adefc193683282a75adc8dc8efcda"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a23e5294331653e40c9e21b305368b332d6db8501932782406346451d3f8c7ae"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "1dcf119886ab097a35eeea7a00800bfc67ea3e4be30dc4e328b30176755ad0d9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "c1f2ba5a4cb2e802e7393725a71c3c9b00d65c261596ee5f2bd7a62594af8142"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "1aa083b12fd035c217a0b72996e6ad5c4e076184a5abe549f2ccef1139e8ee57"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "2a957571bf48701145fcb2da3fbae0c6cd2f4a4c67d9817e14b0655c179a49d9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "4bc0abc06754a2305638659d6b49970d2adcddb9dd786a540c25ffa768403144"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "d2ba0c19e0c0188bb21ae1e0bda66c4066cc3e753f1e745845d35a7f80381962"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "aaed22695d3649d867f346eed2aed979eebbdd3fa5ad1f918782c97d50f613b6"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "63c9986a43e45437624c396eae5b1ea433297847bb5c1e9cfb67343a6eb41958"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "04e275f226cd27d125d58ca592a8359de5c7bed511d1db00cd1757d9e4570589"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "75c5392b3affc16d0b22949f809aa0a7284d8486f0c5bf8d01304784e43b70f1"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "dcb87c3da11b713fa87f56f26fd955c07df3e8ddd046d468ca9fea394126b847"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "95cc34c0313ddedb28c01bb468e8bf0b158b433723e2f51ca6540b8f15ca4d91"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "d34f585c1b9e80cd710f039e5d460674b013f74ca02ac97e07a778d3ecf233c8"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "95f3c066c79b38a5f8382be3cc5e1faabf75877fb801fa70370703fc2ed6e838"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "9a8902ac69249a05387b17f27b17f2582e8f62bd5b036532343ed13fd068895f"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6fd1e199ef60a8fba3c671400deff90bbadb6258ae8cd8e4fda2f8e40e368974"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "0ed0728ad3316a91154c2473bfca21bda79d2c107ef77aed90be00a0545d0414"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "b88846aa00c138d73e6ba2fb93e02f51126b99c297411132d36e392fa8dbd5ba"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "b1a0cdc2c86cefea59108ad09346cbfae9baaad0e192d02e386f6094dbd52eb6"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "35c7c0699d4bbf0f7030b2bfd5ed32e5e61d038d22f2be32826c5ebba7863bbf"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "0fa82266ed0c702038b3b3c4490393dcc88d2ff0a027cf4f1f2a74d330a36669"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "51b09e8f892f40348fb1616360f59ead42d0b9ea9a1561054b1da1f53780a08e"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "a1f2eaad85777327febd7cee2c682f598e91acd12d11ecb61542872bf108991a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5a875ff1f83e3892a318bdf2594c0427222e1163b9fb745407594e6ae0459dcf"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e2d0fa5501c1dbd4c9523273eca0413a729d8cdfaccd3c57871f862018f961d5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "362a69c8e0301949da350486db4fd64ec2a5d67997a93f676c964c13043250ba"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ce62d7b1a1d059f24d4305c6fcf5023a3632ba9c6eb2723b8f60bbb4b53331be"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "816ffb699af8891dbba1401db77657206405433a404002ba8f2171b92cd97a83"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "c2ef380a03d577be8627e79fc463cbf2ce86bcbf3aa6518356099ec1b3cb3a38"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7e28fd96c6e8df2f40b6d52a3734aaa6bb63909b71b1164906a0b394b3e7dc54"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "6fa30c4bfd5a9f62195152fa91fbdd37504b369d54565ffbfd506653479db02a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "b7bcb1c56c219dd4c322bf18ff22d115669e96745656ce1ff32859e4da4c5aa4"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "cae2da3e52f6263be39d17c9d84cbeabf813042eb95ee812521c6fe5706a46b6"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "526bcd7e65b1c0d1415911814a401786a70745ca2080589080309ea7292a32e1"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ad7fb8963622022cd35c9e96ad0461db7a7fd48abf9debaab17dc5b4df9004f4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "81c96d01f71c3d7fe717bb5d392cab81bb23e8cabd841702d41a99102ffbfbb2"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "dda41c6bce72fba115c4cbbc11420464342ebbd00847486bea173903ab63bac8"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "7ba6771564c458d583081af8e036703352e9ac756af06aa2e4705b883987aa4d"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "8386b925f893f0cd920e7f5fdc9b9ba63ba5bed3fbb3a5f58c6628a3b2950766"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "d249e07c307a1a481b52a67da617b02c164d2a6fdd327ba905f4eb6d3447de2a"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "4aa7c98d03c21ad1b0295815ae7344f721ab73cc2e8c3d93d63b60a9011c5d42"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cfb8cce2651b6ab8d1c69fd714aa8f698c975669e1231c02857f4c1ea85f9fa8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9810f3222d30c39140dc50c35b7d88c49a0a734776e42100017f1687bd2d4160"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "354ee16f677a211db8d5efa70a7b27f1a54f6e670b4d0c8650aa24aac8a7aa38"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9643f173ef7dca3103cc4bd03b51dd4e304fa862c0e4259efc0ceecd485f1add"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "90d8d24e927c280a02e69c7149326c3347965d823351b52e5d4cb20bb51f1548"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "cc06173588bf5a38232c58591c0ceb1f773f90ffe98cbbf9f7a32ffe8e999d38"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "7f1380bbb5524e478f127ae00c02f8c13d865e5449936ad1e360667422cfed82"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "01fe37ba9973c9d7ab3c47453a9359555fdf61fa4daf066e61034870691fd417"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "8d4b1725274e62a4452e63f7f2fceece92b8bb4098b8a9e6bf8b32755beb2fcd"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "9380266e84b3b71ee82029f8ab648654728b0e6ad9eb46884b32e76b5ce57dbf"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "d7199e055b3f488822bdd326a31a788e8f2edb959cdff47043cadacf9204349a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "02f2f5fa14e368a8d04af9115a300480db809502c2cec29e97df24273fcffccb"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "2bc20a86a17ac18082944c413f66401b06af84ebdaf9f8bdbb114aca4f45fe55"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "cc44b402b56797436a4d3d5244610a46beef97c0859aa463d3b3d468040b5b0b"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "02c7c985d406e97c697c05cbdfc6f2a34655f690e6a4b0c3772e0208817b6bfe"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "6ab3215fbc4ebd18014da81faae8956ebe9d0ff65db23c97f9800ffd62432743"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "39b21f564bcac0a9308246568bb4c76626c7c6228447784f5fe6493058885b38"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "b7b1c11c016a2ad2e54ab9e42e1b4dd3197a7dfccd32d3f64f0b1f0ba6c6f8c7"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "31f72fab473aab0c3a01f1fbc841cafccc7db6155df5f736d080922574fd5a0a"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "22f71ca9cde0b213b4c8fa576efd2523c30b2bcc3f2116d3ca0e8492ae8649ba"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "ce92b5e4b0b5319fd162a9fa5a8285f21a08535c715dddb8ac742827a2caf0ec"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "f9938873a733b9749f014834273bea702754b8c79e99bbabde9e773b17c384ca"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
