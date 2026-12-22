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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "8258c4b0366a8c5afaea111478a1c98e8e36a4cb290fa54b80d0b367f96c0fc0"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "ff2f956e145bcc9f8c885c72036db4765ffa87e1587b41a21ed81b700e512ea4"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "be7c31de7e9082071fe224904947603d920e60d1f08a9e71d9613c4676c469e8"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "0b2c1b9a9010bf6f92e308ddc98effe836dfe624f439ff6715489f3ece03ac16"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "8b8abe62f66acc1162428e0989379b9e29951428d263ebf15de2e72c36b2de9c"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "549921b791408d85cdd941c28f2939ad467b5b350891c8b70c18a13bb0b93fa8"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "a51b11b4b6a01bd1f0702c5e60de6c9609834429b880179a470698c5502c0396"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e25f46a7e6569aad1c1977fc89022ea8648d8ab07e530978249f48d4452b1c65"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "288a02885fd7ea593aa7995e5e6c45d2cb86b6b3fd3fd464bdb21c97f741ee1c"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b230aca1ef35f72cf6bdbb1702e1137ec0e22ca7ef3d40fffb89662c2f4cee67"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "08f7bc4ca4ca3281a74728a2444650e520a0e2f93f7c0680b896608e04230811"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "22b77bb9bc94ef873839affa889176b74cc79e54f52851f2c97ddd802bb2b8a1"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "e783175a255d6f2792102b5dd1abdd72a9df2c712175210c732e9bd972fc63b0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "f7d675ad886072bd131f58c9ca3373e6a0bf6a974f7a59342163a129d39eb19e"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "0e82877adec23f60a9d93763f2c727789e658b3b8d8eddb01d9d57121124c515"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "628dea781ffcd7ee7c6498bc96131c7e825cad32deea9e56ecbce286941a3882"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "b27f2fcddeee1d02e23fcf04761ed090941cb9a0f6a4fcdd2641d58aac5c60b3"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "abeba71a67e293a1b24868aa109b316f8a0796e6b077edd6dcfccfaaf7ec0801"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "d02123eae828f87e0e19fd4a56efe7d85c73cb85541a33b6aafed7286e259f5d"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "909d8805ef01f28cfc4a77fb291ac0b8220a1e4167c485775287032914813bad"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "b47d71fffdb698da0d5bff11f3c7ef4179f74585ca65a39bc8e7a56699938c30"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "7f20eb5c7d5269016ec8bd41a1df2fc3be3c6c77e652e198fc0c7b6a5edb11e9"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "534b24ff1cd508afa1436177471e8b0d8fd21418f34f6ce120f41ed36aba432e"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "7cf46ed157165b6080a8cf11e5f7ee4e5527762e9cc62b922173e66cd0d1dcb9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "cfac9014b6022d02e63b0566340e6a4a3db24825a7f181b23964313d7935b7e3"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "db52d654e2717f6a82199d50b81e1bcbcf8934a47c73127a9ca9c448f644b821"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "28997a8801cc1bd8c5a7d02408b8dc2020c35ebcd20b5c22abe1d6b3e20efc54"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "beb02b5af4e13b4d887a7a33f98636534bce284bab9402e6366cf08d1e8bc2ed"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "fc0de09458d5ee0edbd594621d87597eb6ce9971a89754f5ef2677240efd9e59"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "60bc337a9a40b8334ca8dc15bd00629a05595ab8d4c3a908b855328f28d7bdd8"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "75f048003c048787145946faa304c2092f5fba5d1473491cc99598b6d9fd0b4c"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "92c941d9cdd2ae76397002a69fb35c9902619a296e9f1e3a40f1e28d37d362fb"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "3b3ec2920afb24ac7f7452c61d7433982ba14b2cc21fc583320311e29e90dd5d"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "ec50b24ccd11ceeebc2dd72c0f81d245abcf383362b49679891dca601952c830"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "a22f1973542cd19c8c80cece0664761f0f9016be7d5df806d8edc4985e006632"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "82d46ccdcefe7671c436071cd8ffdef1f1049b258cbf65c5b53f3108e33ced55"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "ea45d0357b01ca6e2a89b08e7b1e8b4d88618cb69f9d90da2636bbdeef58f7e5"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "8d4701d1f8b9b18f43a97a3bd3f91363ed3bb01d801d7aedd517a87bbcd79fa8"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "a769453db1ef852de13647620695a5865934ad5e56663059bbfe0f5e031524b5"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "ea1679461ba7206ea8adeaae750c93ab76bfad3a7226d79178d9d9d568296882"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "4a589da8337053f01b7e42a1ed09acc82e7fe0b36835ff5df5c143fde7f5873e"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "36380e1ade155b4352aa33ebb8230fd5913e4e2253da5f51b7946e50ea2fc7a6"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "0a425be4a4e326041475ce728339aed256c3c792634f384ab653f8f5dcdf06a3"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "c57f653fedab0bffc648b5a6ba6b38d72bff20f9177cd44edbf1cc81b40e8809"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "a2dc7b7c2ce26cf3c6de01bb6780a364d7da6d555b9ebd51cc37e54f174b91f2"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "c5799891890e02d1e3281631aba33453aa7df6db1a27f4238ad34c9884355290"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "89ce264f86d5622249529dd6b0071e410981395ee15597510a1084b021e3b139"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "2bdc27856c17e2a49cd76c8834398652a49c902e7fd018d47a28e9fd257ad9fb"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "4ff57260010d0885d882dcf0c585a78b6980be753c1ac1d6e036ec595d4b7c17"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "6805fa12dbd5c929d498423024a4e03d619bbb4e26d2e4a61d9806d01c75bc87"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "41fc0e4a2813f7a5549d71163f49a9be660f287e8ee14d96a764143d273e1dce"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "53dc0394706b19ce93a9db70e83564fbd94433e68c4556cf79897ca247532afc"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "04cd0f700a8cde45b98e980c5803df61d93d5ae51e3532a894d5620af02646bb"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "e59fa5feb6be6758d88c9c8e88ccedb7e1224f294f15a5b91739d68216032546"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "aac11bfde5627a9da4a11f0c255ed1f75de3b5fd282fd43a4eeecd7bc3630fcb"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ab269f366ceda63f3873c5b1c1c732c85d56f0c06f4096b419c649e904d056a9"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "d763c15670511ef2ba63184d5a4762e7c66659d28a9672ac5c79c3e2c8cc5269"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "c53d37283141c2d5a266fb314b98e44e1461909cf870fb3ff0358a523f638678"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "9c497688729b423c8d1bab37972e0ca6491afd56b999bfa3f7ef5a1cbd048d17"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "024587af30ca25a80591297907d4e1379bd7cfe4a43f29920d7c7dee2a456920"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "b3af08647cd2f2b62b2797cfc153bb4a7ce10a71f627279ba7299f0ff4af3cdd"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "83cad3a20059498ccc0b4e59e17f79e3c9ddf7660f5d11f09f3f5fef9d7ce442"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "c4a8adb86be4051471184de7f59c4b439669ee1356b10de1a7527b75a32afec2"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "8bdb348824f39781c9a3a88e15bb131641c10aadb22589851a2b5fba4ea157fa"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "2643cf3c4f43b2c87d830b060e5ef8c7d104a3a6fce24a743f644c495873b931"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "f30102ebeaf25481e2f14bfddc4f242539d6a469c8bb6edd25cc93411f25304f"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "ecd8453160fdd54805d6d99696efeef49bc5d0f033cc933805b9880e83976450"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "11ca87362066dd05b2b81e957bb2b6dec4ccc51d478341c4fef2cf5fe3ab00ab"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "e7d1760199b800bf529f6fdec3636896f44b4fda6c26c4710744eab9c00741fb"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "43ad1fbbed97f1b771cb26f0b78164124c43b4fc9b367b6d7f2c32400553f7cf"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "d992050e87471d74177d4636b02bb04ddbffac6b535116fbe8e9ce16954e37f4"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "fa27c4822ba382b3e04db474a5db5a5a85beb5301de1386598c5c6ec79cc20d6"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "3204c116cef5e7f4016c502819afe3ed09629ea706e2a334bf5921770719a02a"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "3322c9aebaa949ccdfa8339427b4dc6ab4752b097a469f15f1e36468716ebb32"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "1f4ae50c426168120821b3dedae0f1b97f7e7554d63e2cbfcb2ef5a141a0c8d6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "491c9b51111beb7834bb65d5a39e2ae9c525b22dbf36f35e4907ad4864f63604"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "8201a9f03f757d8d3a626d10fff3aa9ed0358b02416656e0c05adc6fc586c314"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "c44412b22358661de6c4830b2f23247f1d33d2821bbd2fd9dd64ae0e655022f5"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "fda64bbc7752dd3b396348de01b1b8a6ba2084953cd64d6417d8b01783d7da63"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "72ef4abe5bf34f8d0e9dda1c75e51391708b7230bbb55ea4e2835466cc191639"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "36a0715153bcabaee07c50c1640751216d8c2f9e3aad7f045c7a8fea06c28feb"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "d6dc58c013abebe3db7902414da2ede402b1476d403ff4ec00977d9ea1e34436"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "f1c02d11c3e3c291b332cd07d352f877d3e73df9c5e426bc7950fcc6b255dd36"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
