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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "5abd157ce52082d3e7a896ed343245522061dd8eedb57654fadd9d4344813063"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "b40f17adfbcf99351153b520aa19820f96137d5c8141ff3029b57f47ec692fea"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "423c987d448d489bbd95996a256f0329949d86b285b14c5ca1c42a164ea5e7b4"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "536a41de666db71e25c8d6d2ae174c55f45494fe5f03d0771870dfb09d938a69"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "0717434fc97611a3d7bb9f297eed05ced6f634a01c823386d42e81c24e512a56"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "99b26b3d0ec894d7f4abef2aba8f9a21b5de6639b8648807f68b22de39aa8a09"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "60db28f7af393f9bcf8b0189073aba65fa9fb2cbfe61295c73832ed13e6725ba"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "933fb81b720728f6b08fb20346d138111cffa155beb55b12671b900390c8b0fd"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "a12f6ba428da5b562b1043eafb19cd51f142fd69ac47e8cf3856b6dc5a914f3e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "fa3fdb48cc35a4c7e68e235dea457ad2e8ad2fb45684426b3f30e5bfa6496beb"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "85f8ed955a2b37b51b80c60a6be1ee0e822dd24d2fab4b59fbc3be4aba87aa54"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "7f639ad671465d34f37a5b0bd5c3567e98fd8b0258c670dbf5360b61f4cf397c"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "aa7e3b55f8132c03d7341ef8b7cfcdf568bc7219a47628274f9e801eb4530841"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "2bcd2b0e84b1a2220bdf5943525584241c237b67c0488a4fe2cf318273d48d91"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "30dec92791e8a6778f18eab2cd7f6b58312a6a07674c8807958f7081f21ca343"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "b12a34cd29cb99907afef4a0433ed52c414233656322f55b4b0c2d628506fd69"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "31f383dd2b6e8279ea44218680a5aad2448d3aaeb073e4aa82d5e19af87fc802"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "16ebe787a39fa0b23c5ef87a93ed5178803f2529b81289fe48feb93762122ec6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "24553bdd8cfd207b08bbaa2f30ee68e55da9b8ed289356e1ada02637e27a8dc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "aa4e8d2a33666dad5106ea14d55e0eb4bcf3ee2834866fd1c70669ce7da67e8c"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "b59f20c7b21e485c339f2272c4760d8c11a24383e5647d583a5b7ed07b71508b"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "d16702b504589c9e4db9dd501a9d70820992b0f74502809c3d92888de5c820d3"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "906a6c0cf4df7d604228a433b1f2bd7302336a157a117defe48e8d615530181c"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "e2a78d26e236b1b35682fa8251389fd343f4b28cbdcfd25b9e9897171a5441be"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "5d1e367d479c29228fa2d372992940b6ce7e9be52202dfa74854a06701d8cf83"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "5eb0e5645da2ab9a4d5ec0b4750226fd0d0efad95aea127c52ef94027edcfbf8"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "cd8bafc587632c60fc01b73e0c4a82a33652678325894c59b64dae73beef6a5b"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "d2ba0c19e0c0188bb21ae1e0bda66c4066cc3e753f1e745845d35a7f80381962"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "aaed22695d3649d867f346eed2aed979eebbdd3fa5ad1f918782c97d50f613b6"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "63c9986a43e45437624c396eae5b1ea433297847bb5c1e9cfb67343a6eb41958"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "f21a8e5c40273c5c56a610cd05e3d5f0b232d0baa8b11a40b8825c57951bb1ab"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "397fd89f61a921c542bb8b74f19ab13683b48cc75e4e9d9233f033002bf42714"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "0b12ccee8e1f12297b93eaf4c6309cb3a6fc89128e690c26892024a3f04ab7a6"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "f80693e6ed9d16e8c4d9057aa9dfd3487639890f6ceda3b1b4e68d9256f80821"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "f23f10cf9b46c02282643df62b4fd81a6d9b5b0c4ef517a12e75299349e8d063"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "af9234de8d58350ad68c4627c62dade23ba26799605b8c0d8be8eb965f106572"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "9a8902ac69249a05387b17f27b17f2582e8f62bd5b036532343ed13fd068895f"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6fd1e199ef60a8fba3c671400deff90bbadb6258ae8cd8e4fda2f8e40e368974"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "98ef2c4d8927070f35cba0403a9d38ef4a0728f41fb4af0f8e560fd088800281"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "0896d1ac353ec028c062bf7eeb2bdd8b527fe527d1596fa4829391e908424ba5"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "f741cece61087f3faf5677ad10a6882c352bae044f5ed1cfebd65bc048de9ab7"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "b8786463df1bb1b9c03cf56e125aa3e38121b6b6e5af2afb9cdb43aa0d70a3c4"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "80fe99d0dc942605c2f89d501da8551b072f1d47eba5e764636cbd63ef7ccd4f"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "56f33dc4d60fec6a6d0f5072e92fa3b9f060ae63831b8caf0b5fa90a5c0e4fda"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "a1f2eaad85777327febd7cee2c682f598e91acd12d11ecb61542872bf108991a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5a875ff1f83e3892a318bdf2594c0427222e1163b9fb745407594e6ae0459dcf"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e2d0fa5501c1dbd4c9523273eca0413a729d8cdfaccd3c57871f862018f961d5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "430201992c063d5fc5221336de3a04d5c9a86ba6e2a96a7acc10efdf749afa5e"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ab26e1114996f626fe85f0898b7521472a0366eb2cd7a43392bfadce4d6f01cb"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "404ba2fe8ce9a27158336e9ca1775fe0664bbef525a8f10c936e87ec73ea3247"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "c2ef380a03d577be8627e79fc463cbf2ce86bcbf3aa6518356099ec1b3cb3a38"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7e28fd96c6e8df2f40b6d52a3734aaa6bb63909b71b1164906a0b394b3e7dc54"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "6fa30c4bfd5a9f62195152fa91fbdd37504b369d54565ffbfd506653479db02a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "bd3b8e4a5f5d9411920ab70c0147a57decd8ac219c52c4dfdc814e807fdb1842"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "40efba69a4b67a2069c41fcc0b72b9c2a97339237cdda62af83382643ae0aeda"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "526bcd7e65b1c0d1415911814a401786a70745ca2080589080309ea7292a32e1"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ad7fb8963622022cd35c9e96ad0461db7a7fd48abf9debaab17dc5b4df9004f4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "81c96d01f71c3d7fe717bb5d392cab81bb23e8cabd841702d41a99102ffbfbb2"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "dda41c6bce72fba115c4cbbc11420464342ebbd00847486bea173903ab63bac8"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "d89cd495b061a2e8528414a41689fc912f320245452850ece3b64eb6a8be7776"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "230682ed864cbf6f272e2b119800d3ef53803edaf5390d3f5762db8adc0610f0"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "bdbd37d363e6aed88298439cd7212b39317bd61fa522065725a55d51958421be"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "49528ce4a1d2e6740b72107c4ff5ddb30328de6096e84c77aa59de419585fef5"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cfb8cce2651b6ab8d1c69fd714aa8f698c975669e1231c02857f4c1ea85f9fa8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9810f3222d30c39140dc50c35b7d88c49a0a734776e42100017f1687bd2d4160"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "354ee16f677a211db8d5efa70a7b27f1a54f6e670b4d0c8650aa24aac8a7aa38"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9643f173ef7dca3103cc4bd03b51dd4e304fa862c0e4259efc0ceecd485f1add"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "78a242aa7f07664c6e041934012ed1fa1f831abcdef66b51d62f2b0e9e224512"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "a0b0116432532d77a4723e112283511f5faa418571fa2cb528cc83e118adc456"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "15a39c2396c6a57c0464f04465c5eef3e734406ec17324a2f4a91a60586e5f06"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "a02cd53be82c7c997ecca632f48fdf02f8c28991c617f9f10c93dbb968e47cd4"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "ad2944d32038ca711431ed79a4c70041b4c7f2f6a31dab7ed8d55ebaa8931009"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "1d0db5f2d1dfcfc31791ff63445c6d3a45edf19df25d98f3e4c97799d7a29563"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "0430be182bd989be3751cf2b07b3bd80723859f8d200352ca4c4879440f8ab3e"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "7dcc02cc5e1b4d990df06c6ac546d6f13a87b76a49104b48dfd0497672cbba18"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "c5e9ccbe499f9ce10deb905551c54dbaac145f50c05ace5d5ee4d5f3c985c27b"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "db3aed9ca1686d9b7bfa2e808d4f2a63dfe72da04e4f78659f4c1429669ead1a"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "a431fc171b8eb189f16b8832830fe8bbcbaab6428a56f90b758a9ea643c1f009"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "f83e317eb6e7dce100208a4276d4b907b8f3dc891eef8a3479cfb91ea3639a9c"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "38cab4da0f6420f340c50b7ce149ed148c8c60fe5c36e22646d106a60bd940c8"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "84c4d77fcc16f42245f44771b64bade66bd47770ccaa2e2e722341a07be9d4e3"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "b61d370ed057ebe6c1220fd78f6d5d837b96b5dd299364157578e182b6947783"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "ff886031b3a27f492f76c546be990f51c03c4d5d00a01681e6a6ba39c4ac9a9a"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "36a66d21375d26eff334549074e382240d3c58c32c35e0230465d0f91cadb5e0"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "ae6e16de46635661ca663b2854649d31cd69793ef8b299fda43c58091eda2b84"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
