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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "9e69d7181a1ed98380d5c91138a9ccbe1b1b018e2e1ef35b7ca67ab7cc645a15"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "7509df1cf9688896784c13de8cb8e9cf96a3f0587c24f3f70e2f898eceb8b3d1"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "938c69829cdd5a77d9bba6f9d8290db2cd63ffc6b635414d09cfd4ed987893cd"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "4947aec8ec29cdee54b0e66a6ff31cf499817368cd006c649f063a47b90ba88d"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "272779766890b5d4a5bf8b6c233c8cb5f7a9ebaf6baad2db0ea5b6b8235edac9"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "9957a628cee3897ce894e06a77c74cbd6a06b0068fa32246fad443a8574a396e"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "7120df9b7ffb316a1b90f62a27fbfe066271e7474d1d44f32669a9a1cdd3b1c3"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "4b80a3b6ef0d64dddb4e975336f5599c11953478312cab3bc998906696b2ef67"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "710c57ebb3beae2b84a2b01bad684aa3caeaf489e216e3c5d5070071e8ec6698"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "7bb00fc220c490882040a354458a431917999fe2492797e3ead4a7b83fdb7d66"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "fab2e20780a54f6b7d589c3e9b41373d5681de04e175e0931f6a48f03874afe2"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "3ba405173a7f10b00f7fa54455ed016e68414ec012598379a0f637480a29d296"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "2ca1d85570249f4411418b2b0360121dc0986c07599684532b1c085fd847edd0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "9c5c4a96b05dbef226cc0296f7d54730e05399c23332f4ac028c267874621bc2"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "ed6a1b4391fa060ec259b8676eec606803fb10d17734259eb6f6025ed88c0439"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "974277bfbd59a1bd48174fd3d0a10d847809e08c5366af88d1575feee4f71098"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "255449d4628cedc5ba1195826c0c278aa05489291e87c36782b3cb133e0591a6"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "ac54af5a459ff24a21b3a36a712a39721ed287408fb179bf1353179bb64b6be6"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "0371810fbd0db3cd83692d483993beeba5ea2b979ff66862ebbbc8cd441eb5e5"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "f30c6f8852cc1cc2bbdcffee9a3fac12410b56174a623c8cda1f7ba0a278d4ad"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "351bce264e5924842596f9bb23f54dff0b1ef8cde108d2dbcf8a0ba84be46b6f"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "0878d47312c20d0b35deb23448bfe8a7ae152b906fc08bceeec23593cc79e1f9"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "d0d785ff128fda542af49863ed17811231df0877b9afb82f99360c4b377cef39"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "a6ea7db733f63e4eae984206087301eeb364d08e939ba86424fd7664be2daa95"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "94be4154eacdea18da1afb9c5422af192745fb15bbeb646fb7efaa6620101aab"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "5e7a2b0f8fcca83691270d82eb211e04c3d0c73db2fbf87c627ee60b11260dc7"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "104daa11040fcea19c8208e1670af01abfa9fe7e250bba256adfc7e63d1c7856"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "66c07a35797ea7d53f15c7f5c0aece8ca29e80b75966aa75f3da42a4afcd96b9"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "e5d26284f394c4c57108c75db36794ad29bd42af45eb4ae9de34e4c3667552b1"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "028bc31c42693d2d3ed2e64aa7fea8e43760d64cb8f0359d8ca6af3a32c3fb29"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "be7916f3ddb45c7e6a2e3f5af9032daf565ab5d0b530fd6b35946b2aa84a24dc"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "9baa2754a2e165803698de357b1bf17e863e116f64ae0d5eba884afafd1fdf3e"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "735c0a431338758e395d6cf7e1dc1c1fcc797dce00da1fea54416acf5c21a8fc"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "b6ab7c4211895582d12b2a8ff07e7fdc359acf4189965638412f3af4662bbc05"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "5c53317d86453db0ef5aa3554514cb4165e7561ddadc15b06ff49b1f8ed23d00"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "c73684e796806692b709f9acbbbe9c49943256dc115599c0916626a73284b553"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "605b997b4d22192af97454e0f9b51ad457e00704bd52ae0ef389226fca20e347"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "6a747d190f046877f8d108f0763a3b94be882441ac993885060608ffdad26358"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "d814035feb945e2affe53efe8789102b3f22266a443c77b3a832a7b4dfe655e3"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "b3dfde3d76700e9813c641f1753d80d25cfeaea3daa839756dbfa826635e6a16"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "2a9aa9567fc9fe5932c57bdbb9816592d0af2e4e124b89b8d842dd01bd5f47e8"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "c371ee6b0c724eb874164dc814f07a9129e516e05a241825bfe924ae6d9a335d"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "ccd468d419fbceb15493d2870e361124e6c75aaa9bd9450e1c6f84398f2f7f82"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "55f059a97b58916403102981d020ef9c2736a0b50694b11b642c3bfec2a1e93e"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "aeec2ab111e83e7a20ca02714c6f3965f9825ec76b79b697783c0610dff6b336"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "5152f268dc89792cac044efbe6d0f16f684788f22dd57659964e272bcdc8e06f"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "ff0a496a51445175805a9518431967d42f06d4b0503a396fb49d02d955cb2faa"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "b2d2fed75e3c4772a336abac898ad3e5b332149150b361b65f0034c6df9b587d"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "b4d3e5cbd1f24d08e3a17d7671ea76b8517c3808446793f3f9af66047666e759"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "1d8246ad53bbf3034cb01468f5e166c434dc77965bdbf4899a0e5e6e8a4a32b3"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "60a9d2f6dcce5e0169672b4188ddc6d9f323ba6b2e3351f5e944dd84e065a81a"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "869622739c7d73c2e08ed8afbd84e01164f5b89d9deda7e3168dbb7811c9ed15"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "22db9a548c9c43683877c0269107c56fad8ffb88c36f9e7ce3a8607fc1c2bda9"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "fb97e3e77f5212ca0c612e51aaf6f4dc4989616a83fde5fc368a83e23574e082"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "cded7bcf897a228b7c278db31727a58df8df831cd5d12e3f02c8d2da98f2d7d4"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "c5c3e597ce157d3df6b90452f65464f74d214e5a997f2c860e3d56f0240718af"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "3a29a977587ef52f29057839fa106286fbe28bb64839b63185597678c6ea8a18"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "bc73db8bd763427069d60ff65aeaf34d1a097c86b4fe3fd33ed97a015772c533"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "6eeb47258d29b86283b2962ca4a9e829b453e4848cdd6ccdb2ff64686450ce8a"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "7cedf72b9a6e95aefdae89896f77ee80a78bdaaf0e2958e955b7485d9f9d3566"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "26f59c85bdd7df0e5b36351404b726814d8b02a512550a8127a5173710867107"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "5e554597efbd5257cf02d42deb4aa17601ea979e7a3f498d38b00b46579c6411"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "1ed4b0012a6d05f7da8a4ca89c6edb21361ada7f2c20b834e7da004d981d4608"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "7805d5b83ce9d2ad6914bda7ea6a1bb2c75ef1ac943e094018873d6f97c65f20"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "b56c125b13717349dc20f7c4b17fe0397d494e5039b43729b5e2d087fb462ab2"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "44e0ff5aaad04e509e71c98478ec1d0b6bac9238e052513c296c2e87e70f84c5"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4d35a552cd1ea5cad4f99033323671e67ce456f7e615202beec3657e49273311"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "564ab56eb896e0be4badbbf6eb335c295f88f462fb03c24ca5a09e8e25d746f9"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "5348e6a32519a98233793e920832777da72cd7f8cdb51d6fe75cdccebd145bff"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "f5a36435a999a6324f210d2caef81ca5c305b476f18d3ec8ebfe5ef317e9badc"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "2977022ee4d30ee92b87265ac9291f3a6fbf3f16546d9ba67f7048ed68f240df"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "b8d646646b61d2513afc4d5091c8f6fd93820849841d28907d73edacbd3b326c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "239337c1951dc94ff594a1c14cffdc3fa4bc57cef3e104c30ba5d37f6f76abac"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k", "01a372f7003dd57ffff234c24b5de0b873b7129decfd1dfb139de66b44f0f88c"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "067daf949d898f4e2a9c6dbad3d20ed495afc99b70a5b02e768e624c89abb46e"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "88d0c6ea59e289b3b758ea9d5fef2750a85f3a66ac5384bff7674bc27815dae6"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "a49ce94ac2d2d5600c89eecc982fd0fc975bcedab1a4e392e80e874f1545f81e"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "639b73c863a2b17c4ff7dae60de6ed32756e394bad258cb0826a083c8a45a5b7"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "977d12d197006a2e1b5dd2f2c0bb200ec7f1198241b68f9e6d40ea04235f3050"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "271754d9765ac54bdb1027817d251377de798d82332f076af0b570474cab686f"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "af8131a5ac5ffb1c1fa6602d15ccbcefab233f23e1dcf64c8cbf29323f24d24e"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "c5542560b811661a4c05944495ce2e31ff237e2d68b767fc022643a877500da7"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "979cfa23b905af89bc784a09884d1cc675e292e78a4bf5cf8f53c118920706da"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "2875971357b6b04430855abcbca24daf4ea9bc662673e4b7e0a1258a118960a1"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
