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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "b7a8925fda50c52b644f9b31459f95e8a8249b2b9ea76bb618495cfb0fe30124"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "2cfe8ed0977c198b1cde7a410a6f1c290f06458f232b817caeeaee3ee18acef0"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "d245a9e01efadc1344574e2eb89ea234534714dbcfcde91b1b700b46c37d5cbb"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "56d4c41ca7ca295f83e51db5ece6153f26afc92078b8cd9dd36e9e1215035abf"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "a3b20425eef135d4bb42e36172ea6f54239ce0ed5a3a8fdcf7401d2b0ffa6306"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "dc9f41f3331c77015eae71c02a8491263e54b645d7ca21d67c880ef6ab5f3543"),
            ("route-7-nt51917-13-general-merge-14-not-applicable-7-generic", "60db28f7af393f9bcf8b0189073aba65fa9fb2cbfe61295c73832ed13e6725ba"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "933fb81b720728f6b08fb20346d138111cffa155beb55b12671b900390c8b0fd"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "a12f6ba428da5b562b1043eafb19cd51f142fd69ac47e8cf3856b6dc5a914f3e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "cdabd73376137e723250af7a80dc2dfd51f43dce0ff6d5fd88d6a32049aff273"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "08fe4b2e1ff911a518e1a250218f8d74fe6e7a54bc09b3024713e94122c417c4"),
            ("route-7-nt51919-13-general-merge-14-not-applicable-7-generic", "7f639ad671465d34f37a5b0bd5c3567e98fd8b0258c670dbf5360b61f4cf397c"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "aa7e3b55f8132c03d7341ef8b7cfcdf568bc7219a47628274f9e801eb4530841"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "6f15fcebf1c7a3a1f5f8e7edf8a6b37e241ec41615921a9f8a027e75573c8c7b"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "a04abcd777db93f18fe5d7c11dfb965b225cbabf41e1bcf3b54bb99220aec6b1"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "1882b8a35cc9be122e5e3aeb2a14aaee260b83c05f85310ccc0bb7699325a28c"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "49f58cd778b91498503aac0ecb2920ef8f308942b5bb6ad9e07c68bd6e8eb50f"),
            ("route-7-nt51923-13-general-merge-14-not-applicable-7-generic", "16ebe787a39fa0b23c5ef87a93ed5178803f2529b81289fe48feb93762122ec6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "24553bdd8cfd207b08bbaa2f30ee68e55da9b8ed289356e1ada02637e27a8dc0"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "1468cb28c49d662b2d4980aba262bf7ca8a951390ccca31f0cb45686d1d2e977"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "5bdbc88e4c3abde3b2a91593790ce4968646097da7382fa000af1f8b730c0a6a"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "e34d6a4a8edec83137c3b89c35aa64260c58beda70ac43a1dc51e16b99de80f7"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "6c6e5018a38b3878eae0e393749efe7ba699029cdb1f829a38f2350d34e72175"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "225fff5b3517e4e2f26668a509d399a8d7c616872e4f9daeb3acd9c6e42f7c56"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "2d504a63e4163be513de60332dbb247ccfc5f6850d76dcae60ee94d59f8d4e4a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "a4d6813ed00e360db295403d4d5830120a0a7845675718bd117c603ee634eba1"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "e90137ccc179826d15fdc0fec426b7e41371591994b14e7c9a8028c24d006ecc"),
            ("route-7-nt51926-13-general-merge-14-not-applicable-7-generic", "d2ba0c19e0c0188bb21ae1e0bda66c4066cc3e753f1e745845d35a7f80381962"),
            ("route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k", "aaed22695d3649d867f346eed2aed979eebbdd3fa5ad1f918782c97d50f613b6"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "63c9986a43e45437624c396eae5b1ea433297847bb5c1e9cfb67343a6eb41958"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "9064dd159722ed5984518b2b5365bdbd3997db0872cb7b5ec528079b944f1d11"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "9a7b4cbbbbc8cc98d9f810e94132bc3bfa1fe365413bfe508b06706a91012902"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "baf7d2d33fca3d4f827aea372361ea3d39c74efb01e97d7de4c6eaae878eb828"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "0cfa42b2d3c51bda0c7d4210ec7ebae7096d447f3e98ca93820235ed26dc3a2a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "de74290b893f14fd77acae73fb8fc0e19f7b128d3ef6395e565ed243d2b66bd3"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "2e76c9f4562f13516c9f2ed527a5498d10cc18cef13563ed62f872314e0e6e2c"),
            ("route-7-nt51927-13-general-merge-14-not-applicable-7-generic", "9a8902ac69249a05387b17f27b17f2582e8f62bd5b036532343ed13fd068895f"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6fd1e199ef60a8fba3c671400deff90bbadb6258ae8cd8e4fda2f8e40e368974"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "d046f253d40ed898364f28b8f7678d49342f4367c605ff26b7129399a841be2a"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "ac43b3c35da7e809e4ec218719494199ace22bfb8d6cc9c93d21805110341bc5"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "a14521c15e799c7302d9b4f8ca66b08f695aa623a23f875508c170bdfeeafc78"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "26fa0b8b8019d1e69cdfb2ec2b39941558c9aaf3cfee080c7833724a7292b481"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "73e832c73ef3a4d6be8cfc3aa5c552acbe2a1410d36ed1babede7c12bc8ba94b"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "b37bc93b825d77f87ae4a701acc541a5b6442f5108b37303f4be974c5a586be0"),
            ("route-7-nt51928-13-general-merge-14-not-applicable-7-generic", "a1f2eaad85777327febd7cee2c682f598e91acd12d11ecb61542872bf108991a"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "5a875ff1f83e3892a318bdf2594c0427222e1163b9fb745407594e6ae0459dcf"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "e2d0fa5501c1dbd4c9523273eca0413a729d8cdfaccd3c57871f862018f961d5"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "286af0469372f36f8fb87d11f7b0276ea599d63373113116d559c0747e2a36e2"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "28841945e61c84b51f5df25620eac8462883ce8e0d2394e5433d03410509f99a"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "e7c2b6c9925b095f0ad8e071f1ee0adfc65128c8f6872ce30326b26d5aec0018"),
            ("route-7-nt51929-13-general-merge-14-not-applicable-7-generic", "c2ef380a03d577be8627e79fc463cbf2ce86bcbf3aa6518356099ec1b3cb3a38"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "7e28fd96c6e8df2f40b6d52a3734aaa6bb63909b71b1164906a0b394b3e7dc54"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "6fa30c4bfd5a9f62195152fa91fbdd37504b369d54565ffbfd506653479db02a"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "582838891e566447d566a565c826b52f85a55a3355c3b89b953178c978a2b0da"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "1122db3c7e604fb0901b4da7aaa6ad01e6fc6ae06efc47e6347d7bea5cf6614f"),
            ("route-7-nt51932-13-general-merge-14-not-applicable-7-generic", "526bcd7e65b1c0d1415911814a401786a70745ca2080589080309ea7292a32e1"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ad7fb8963622022cd35c9e96ad0461db7a7fd48abf9debaab17dc5b4df9004f4"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "81c96d01f71c3d7fe717bb5d392cab81bb23e8cabd841702d41a99102ffbfbb2"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "dda41c6bce72fba115c4cbbc11420464342ebbd00847486bea173903ab63bac8"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "0a24329700c21cd7784f42876492684ab491c4e196452bb52b5ad6b0dd932130"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "a87c6fc272183cdc53212d8e3353b950ee4aa914c3824c0570528168bbec2f71"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "badfb43f4a60dfa010f2622a4108af097fc7c02e3b8d6591697093969e44adf4"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "f31afdaf251a2e35e2694e2ffc6239ec99bf729538e2e93942d8c9c8ea18a31a"),
            ("route-7-nt51950-13-general-merge-14-not-applicable-7-generic", "cfb8cce2651b6ab8d1c69fd714aa8f698c975669e1231c02857f4c1ea85f9fa8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "9810f3222d30c39140dc50c35b7d88c49a0a734776e42100017f1687bd2d4160"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "354ee16f677a211db8d5efa70a7b27f1a54f6e670b4d0c8650aa24aac8a7aa38"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "9643f173ef7dca3103cc4bd03b51dd4e304fa862c0e4259efc0ceecd485f1add"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "78a242aa7f07664c6e041934012ed1fa1f831abcdef66b51d62f2b0e9e224512"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "04c5f121350bc53b076a423c2c5b6389637967cfc6b8851a2dfc1334589c41d8"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "617db8d777111f33af6a8c81e0d763bae0bd8283dc2cd4eb593f56282d1ed7bd"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "66f95c3a11dce708f56b6753322581f232be65ec0da39fab414ea2132722380f"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "bb285dfa4b54d5008a71e7622458beeb9f37f17b01e08fa46fd1c149df065bf9"),
            ("route-7-nt51951-13-general-merge-14-not-applicable-7-generic", "1d0db5f2d1dfcfc31791ff63445c6d3a45edf19df25d98f3e4c97799d7a29563"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "0430be182bd989be3751cf2b07b3bd80723859f8d200352ca4c4879440f8ab3e"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "7dcc02cc5e1b4d990df06c6ac546d6f13a87b76a49104b48dfd0497672cbba18"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "c5e9ccbe499f9ce10deb905551c54dbaac145f50c05ace5d5ee4d5f3c985c27b"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "973ce88a6e34337530f3116a76e2200097309bb382af4cce326e4172e0ae7cd6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "66989ab0d86dc4b5e2d03c54f688d88a63eeb6c72859c5ea83c8ac5f6ba776b8"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "0d78ad7555d479c3499104ce6dc96a079ccc9fcd54a0b65e18dc4602a64f3f46"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "ca07cf7275f86d6e4880bee4ed2428fb1f500df968cfb716f9e273eaa9bc01bf"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "234d32d9974f52099ddf6d927e13571b8b9b42306028de5521cd3a9580594943"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "2fb00eb1f74b82427795644b8832261e43df2faa24ea08ca9e98a616d376f8cb"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "c1f62f625b9757faaf6634207cc107ea0cd7b29898f29b36b742852a07427297"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "b19ed4d205e850410e46ec35e77ab500c0bb723ac65982ce578570592914a3ec"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c101593504fa3fc80598551082a28b1a3f49ba19f0b5baa912f9a016f7f834c7"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
