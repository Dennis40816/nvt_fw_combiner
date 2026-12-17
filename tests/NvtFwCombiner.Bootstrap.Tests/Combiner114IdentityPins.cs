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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "52ea6520717c2e429829d7d8656d1a023a10cc5802fc1689cdbe4bef162ff73a"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "82f37dacde95ed69d614fa4e8678e0a0ed4f2bed990274574bc23a8d2bf547cd"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "faa1a0551a24d208f6623293caabcf1cf8d6dba6aeec41bd56800f881d13895b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "501787c88c89b0be81163636bc25d173f6499f4a6f766a0f361ccccd77cc579e"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "f3f97783a76d34fd4a7aa18f18a114f35926385ad7099b4efd6d4a6674726326"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "36e7cc3a20653536f6e4c085089fe4eb4b6bd490bf12f476a1f087a56ed99a25"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "45d62179ca539bd9c93c07eba110c37cfdc321aa5b854fa8209ee1049b829516"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6c34d42cd9e64a179c8a45b3c5423fd4079a660df9be74b06734199f0027feec"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "dac00c260dc8332779ac3afe9e8c404615a628068a22645031cc8a28fb313799"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "425d56824584e3bd19787c9c13646071795a423e54aa685d687a4a4c8f610659"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "a23eb039fee0ac24f921522c1c87567f088d8b50fa354c7fc558e8b241b1a010"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "60ee45ab1e92c4eb1ffcea5b6fe21827322c23af4867e93604367ad755da740d"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "dc50921ba279c8f934ced6d19b32414bd7161647bb684e7ff46f69b98e06f750"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "ec734da5ff1bedf194b30491211e6de021b89020c893d71455a59f864e92d9ed"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "50a9861cfb74cb72598ac8c089139da1bc96a815ae462ff0184adb44486368ae"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "7af41163a6357769f7a05ec7a3f80e944dc6795068f9f2a37b8617755fcb743a"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "1f96dddf8e9c20a4f14428b9b96d00ea39273ba6ee5ef22fef6eb4bb72a98283"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "06aa5cb5261f9deffd569c6e755658aa4778f7929e44d2b2472ae659f41a7a94"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "5a4fd82af4643492c09df0eae19ba5c5b17198504c5ccca1430f8af548a1d987"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "b8b8fe14d292d95988b161d7a49fb5fbad16fa2e74da445417f2bec92b93aa40"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "ae8f56fd89a0b5887de9cccbc90bc3cd76680e7fa49e414f00d36a24b59cccfd"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "cbd0f9a40736fb42279a9c01702b8a024fa3647c0c102acf99c22cb4b7212ab1"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "3ed7fa091407300115c69276cbb5dc651c20cff6e2e4b1b5526c38a698b9e12e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "1ec2ec82015429f46c0b05c363a27c29571dcf8c6d1a976650dbf89ce0c07ff9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "cf0d8fe45de22b7dbe4f1acd7975d2106b1aa9391ca8de4e83e7a09e882eb932"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "9e0f47c2658725a92f088fbe13bfa3318f89539918e42146ce97a6e80a5f669a"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "35a6133eae4fd14043d1660f9b36297919ce3a83adb91e43e8527a870d2a9d5a"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "bf732bee5d3a84e04171199709797a7ef9166fd55688be38021120770c7ecb3e"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "18197d6e2a3e925fec59fa31d4d98cdbd61d27ca9aa27c56f9cfa96f2bd4e4d6"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "78d2efe4e29f0a531621cb94ebd45adf217c9de9080243c7a61105ab5f4b1bc2"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "fa33f8f5f1a325d7db43991c4eabc1bdb9c18a5338c42d8c57964dd8ba04238f"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "3e609e925bc1e84c402f4b74a7ccd678c7a723755f7846eb595b794293dfba0c"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "4dce0cfe20a626cfd0c0ffaa7ff06494c8cdf22a92ca7f73e7277426213e2a0a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "548e841e9d6fdc40e7b390d2adb9650811dbe780c82eb167cd2bf9dbaafe2bea"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "2fc9d97dea39ace018091ff642b473047d197669c1145c9fcb0b911ab9a63af1"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "fe7e6209c657352c3f991ef1ce3b950b14d135c484e32effa0481476f60dfb1a"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "6f69df456f58934a2e901b6a39538935bf23b798c4661b78b82b3b730c2afd05"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "e37633cdb3a8bd7d3f49b19c50c2055dbb9d9a045d4ed8e709f93dee34824cad"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "bdf537edc326bf17f71b0bdddc88a4995fa0cc551db5e7d5fe1e1e6cb35fef51"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "2c903c99e912262fe6779e517ad9371754c8b974a7073b39d526e3b87a5119b2"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "882f800945bd23ceecf1aecca6e39ae90f5f4009b213940a4aa26c91f7223311"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "5cbb4ca7802ce33df93c2ed8b30df34f86aae7804af57528c6e1ef4494372265"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "2eaa9d66ef8826030e9299f6436552eea2f7decddcaf07ac69b78d5888299329"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "b2e0881464f4d6ed01c5e3b525d530423975b3270480998f1f5cfd76527abcf5"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "25472c4a4899eaf91d88f5866bdebe2ee62f957d9961dc19f2dfffefe176ee46"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "d61256028db4702b2bd815d8594aeeced76709d97b2680b658cdddb89b9421ea"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "614b821fc4baf02c8b90413fd804081bb15b87125740bfdffb6621be89349f4e"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "a051120a8985837e1afc6713dc231c99c2ce9b44f6a6a475402298366b0e9742"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b429af243ff0afd888f56da5b0754b00da713a71c0b9c8c79ec6bae54900eef0"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "1211a563b2983e2b25360fcc88a123a2b3e7d46db801bd3ebc1583fcb4439ab7"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "ee127beea882bf6535bccf69d451e2f49c3a08fe6d1060b7149dd345dbc1a7d9"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "ca2dd2fa6922583943140e0333796bc8afbb2e709b37dabb835bf236eaa0c8e8"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "5279a0caa7b836d3fb73f3dfe1acc11be3bf2108b7e636713eece89999d1af7c"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "3eb5421f775c1af861bcafcd8a209037024e90d30e600d7914e18c87dc9d5b70"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "88cc46032ef9447cf146c9d58b011b63265689eab795b5b2975d795cf3af30b0"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "81030b56cf1e2cbbf10185d125098c5e95d7b361cf56fff439b28bb6e5565545"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "9315d20bdde341a6f97ed8f6d74aa4c458d0b84029b2b408a79063f01c19b161"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "34006516ea8fd61d36411ce3d6d061e1eed87c104151055a4d35b42f07aef31c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "c1b7e97b173b20114e21be738e589ad8bdd346f6d32eea2e952d40c505be5144"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "f6469b7d1100040d3b9fe4183dc17ee8b032ce6e1e104575541ff11585f4318b"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "a81dba2af299844de78e3d5fb23b4a250098b84e7eacaa1918ded3522361c4fc"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "e6be1b5b10fc4fb6396883bdbc64695a335d54015fe1a0748e66f8b725adbb8e"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "11e5a6e454358b02f09bf808d4fae1bf0c0d4adee01ee00fff13ad3a4ac63e2d"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "a78e354aba7490ba62daa49d88190bf7cd32a644cfd2412a0ed9028018b44dcf"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "bf739c95c50e9ce4f81c832cbea5e0ff10b6387bf53b0cce5a99a436abb45c3b"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "ebb723d5a5b0ff2a0275a9956e01c1fae55ad6259b94682f39c68200aba61f7c"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "a0bfba94e7a82b2f272869b453025f39bd5535f3c13102df593ad487d7e3f4f7"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "ae0aa93731ce82ceadc4cf87b9df9298c3b9260f6c6419e0f721794eedf32ac5"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "bc7c751a9be9bd7223869b4e5886242ab187b9056a33d748b38a70e9d828a258"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "641075b1b047505e023f879d7e7d80ffd4da866398bff69439951e49079d6aa7"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "224b8e95e8bf3f77518b166c28aabe60a4c20032177f8a1f0a3601069ed8855c"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "d96b81b0c97a83075395848094756580d8ac30e4d9e98e3bec8bc2a91574a2a9"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "8b2b124bd2ab577c6f4e58e42b027856d405c13e7f43032872d9869b42770d21"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "4bb59b3adf10c74690ff1e982a2e307ec5b43488002525ca76bded67f4502fa1"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "b061fb60af936f9974228d72eb47c503750ea1fae265113037f2c8a5311cb2da"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "8805c8c8c7ff8ffb6dca85d27a9fd180712a8a8df977297c73c7b450488684f1"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "22b1bb35299da5f0a571a84380d85596c0f64cae7996e9989c1328ee92aa37d5"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "a072de8abf6b8df0d7d403df7724d69a0f3a3276cd0a534032c7448977065533"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "e841e1335cd4de4d9bcaf686c18324b9a3c6f68c03e3d0ed599325594e2eef4e"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "4b0de29dd5084e00b713233175e20b1ee6042e568d0d5ace598afcd1c25e8f98"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "72c0960fa8984dfdfd6564f4792c54d77b597278a2958d590a7e42fe6477afaa"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "e77d2dee825e32a162ea52048a1187d717ba42c970665f93443e4a749e5d236f"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "19294f1d97840648751e4b680a0a00405d7e46a61e8ff1643cc7a120a6be8e30"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "c4950ee40ab202a005fa993fb605ecc642e4af86531ad5adce036ff593c731e3"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
