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
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "32997203fac99d4e73a8bbe851fa683abffee43dabd4dd365fc50ebd7ca3174e"),
            ("route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "8f97f0377bd1e3ef741369dc4e9f5b8a7901dac0cb1f2ff1f52eec6637ac3b2a"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "cde32e407bd144ee8cd5db0ed39818d7b1fa55563408f3d399d3d30a3d0aa21b"),
            ("route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "552b42dfc29792f64f1e30813645084b479fbc6de2031c6970394298a72c762f"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "c5fb2a225e5001a47d7e0a04db8c1d9c7fd389fe44f444efdfe25954d017a184"),
            ("route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "84fe3355b65bb8d12ffe7f27b17f9fed76be535ff2fe8e0528b9ce0c112fb597"),
            ("route-7-nt51917-16-customized-merge-14-not-applicable-7-generic", "800c83210c2af1ee47f937ed1d0b59e37f272e60a60db53f60f2b28a543dc80a"),
            ("route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "e440787856d9800e69299606406709a1b272063ddfdfcc8367890eeccd235a9a"),
            ("route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k", "ebafb88b79bfbc20371f7020419d4c893905c17f370a28929430bd9f304c16e6"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "cba9b6dc455fa6cf60180f8969007aa1922150d1076301243fda91767283036d"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "db24a7f591993911826d16794b1c9043af794310827030cac24b40ac21067495"),
            ("route-7-nt51919-16-customized-merge-14-not-applicable-7-generic", "9b41fa242d15dfde6aa0783bcbc42c3a9f934e426bbb8c9b5bfc12353c56d56a"),
            ("route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k", "9e5eb5473648127cbe4a3e24b93fea3336885d7ab39859008ba977104165c688"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash", "f2ca51e9b09f47fc8a50d0a9d6551319dfabbc041d8039c9b0f62a18bbcdd5e0"),
            ("route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k", "a1f293cb01ea2dbaa780b1db66f92e65352d3d128a561db028419022003a41ea"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash", "3484d89f66ab05b9d53cd9c3126a0877c2ee78f648ee1b5c8c5b9f7d9ed22321"),
            ("route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k", "d808f20b78ff0e6fdf90118c7f49eae4b22489e3f42271f3ce315316cab74287"),
            ("route-7-nt51923-16-customized-merge-14-not-applicable-7-generic", "f762398b4db7c65327b237d1b1e5de975d1dc37106b961591027f558fa7f0de4"),
            ("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "6e398320062c74eedf04bc33ae26f3a26bff4a630b48a6a547ab92d44da90336"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "c67378a74a4bc9cc8f05148bcfa711cbe02bcc38e451dd13f5777593889ba0de"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "fb764b4d6c959550d51f42780658f4a5a1cc5e7d3da14d02f239164b08b089bc"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "1861c7602907058110906d50981052859be7190b015ee467b8e685d8e6043e69"),
            ("route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "82290f19331c8a8b38badbc09a96fc4f5045dd088b70979bc70d78ef0e33df4d"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k", "d93b9540a1cedbe3b1e6332002bd9a5403c176101329dee3aeb1e0bc3bc918b9"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k", "63a6a2ae0cd74d44a5d389f7fc85528502abe762fcc37833f54e93a781e89f82"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k", "cfcb1a4ac6d5036f167a05d9fe5b43143b3a640e0cfbfdb5270fb1d358175a83"),
            ("route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k", "7de1fe990b28c326b76e0846c34e49c3be0d6ad8f521f258ea83690be9ded014"),
            ("route-7-nt51926-16-customized-merge-14-not-applicable-7-generic", "18a043ae31cd382e401b178c2ee17eb3fab560ca07f6c262f08dfa292b992223"),
            ("route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k", "4f0c89d52ec4cde30f8d4a5fcebed41ee2d6369dc91bb0475dc8980e9da2fbde"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash", "bd5daa5243ee2f3aaa9ca6a0e44045cb2c774c01a8690ddbdfc005eaed9fda26"),
            ("route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k", "28e689dbcf6a8b95889b61e6aec012298e85e73eb71e7d3bafd1f10b7c509cb4"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash", "516095a0fd28c76a0d012ecdedd0e2d55ab23056c4880a373b81278afb3e44cb"),
            ("route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k", "283ee034769dc7b16af172f70c0a20c062e35d50b99e70b8234b45c6bf229851"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash", "2c6092b4f43f7ad0be7122d00840c213a3481553c527ff6c2e6d6a7cb64cc62a"),
            ("route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k", "e9f6aab08f887f6daea2e750941be6d0d7b659263327ca959d9299256c5cd2f6"),
            ("route-7-nt51927-16-customized-merge-14-not-applicable-7-generic", "45c0a1e5b0972e303e4bfe7f7dea67d3ba85850eff259675df594ec786cafc47"),
            ("route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k", "69b74dc96bb178bc36adfa2184312bfc97d5ab8ac96a75521a37b4dfcce7082b"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash", "767579847da3b5461bf935f7a9adf2a41fffc373d6a49b2b11133e5d9cc7af81"),
            ("route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k", "31da27481b53366f5c9825eccfe67c0f82eda369d5c8376e0573720f913700b3"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash", "db16f96662e8b4196360d17baf2145c5c2878cb2693319f65ea896493703a370"),
            ("route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k", "53a4d70593b9eaec0f100abfedcfd836038a1f8dddf75257758f53c8bcdc2ae3"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash", "0fcdcb552aa0c4d709a08c5ee81abbaad0fa9dfaa1ee06d7d2f8013441e6a47f"),
            ("route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k", "00acfe9825cdad652ee09c611a0c6ca0fc2d630b6448151e0ce305855f6b3aea"),
            ("route-7-nt51928-16-customized-merge-14-not-applicable-7-generic", "cf1c437e5702466d8e2fc53d7a59ea6764084d61cc05538ef407d3a4f1599722"),
            ("route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k", "f7bef50f14461c8dccffbba228e9a67c45479298e50d972c72e9887887277483"),
            ("route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k", "262acc57f57a3c9428889c8772d271cc0366f166fa7ba767c7c4e1142af0efae"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k", "2d0c6676273e7a75f0d3577e44f4b97ced53be2216661bf54da0ddb461f51c92"),
            ("route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash", "ae335654b2864ee449d495033e716f16656549d082582956cc304a22e2c2f760"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", "67f57dca20856eebdadb0287201fb03405753e7e123224507153ab1f0824ef76"),
            ("route-7-nt51929-16-customized-merge-14-not-applicable-7-generic", "d71a6c365e407f85d23fecb95a7f5c33aaa209aa199088c9921db4ed5148be28"),
            ("route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k", "08b85937f37f2648b8d12dc52d9595fa5bb8a4c9c96f23227ed661c2979ff3df"),
            ("route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k", "c5d32d25c283663a8b075ec17632e172efc1d90434638176caf8abac9683d122"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", "8869806e74f28f93274dbd2afd9614dd47be95ea628e13b99a65cf92427f3f5d"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash", "462a41d8ca20bdccd02f0067c2d1a139d7c3063d41c9b64bdc9d578eadf59db7"),
            ("route-7-nt51932-16-customized-merge-14-not-applicable-7-generic", "4a27bc4834e817cc0c0c3d6b600f1e32bc66f208564fe6774ad4165c027be947"),
            ("route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k", "ae86578699f386fc5af4194e891b533a65ed30e99799e264fe0b3e38c3e79185"),
            ("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps", "db97124ec6f2b06880fa8251f0dc58046c12d6015ca86f0a76acefacfe66f4c3"),
            ("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps", "c6a25691ea2006a5bc3fe6d9f225992c77824b55f80005a277c39e4bd045a79b"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-39-nt51950-ctrlram-fw200-single-full-flash", "2642be9fe45d72e1cfcac6350eb7da846de96da4a00bb497659dfc8a8b6de13c"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-36-nt51950-ctrlram-fw200-single-tp-work", "3bc901b3f4845d6f643737edfabbc3e06db135532f26c63e434ff11691d57d2b"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-39-nt51950-ctrlram-fw1x-cascade-full-flash", "6224c0ff6ef5a5c1199d52451427f403fb681a604e0e6958299e63b62aaf9bdb"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-36-nt51950-ctrlram-fw1x-cascade-tp-work", "db591156e72e933143e8eeb78b79528c461cc5fd98efcee7c26b53859b9e0206"),
            ("route-7-nt51950-16-customized-merge-14-not-applicable-7-generic", "f4ef39a04e3a89f1cd4bb66d8e5cbb2b991b0abff99c097bb193651db6f5f5b8"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", "1ec25785b5ff74eb993d3c6b7ae908046f5381330e26c6dc9d76841d5a746734"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", "b804776d687f1f3115b3bedd6dd08beb0cf4432bfe483e1040ccc14460f9fd62"),
            ("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", "4a5cd582e1c8644a6c50375119e7b6dae57403d42b8130f95c014fe6f9c4d233"),
            ("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k", "4f3893ae42ea2c92179d2333f4723444af777ca48a0b4ecf48cf8d117bce4c2b"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-39-nt51951-ctrlram-fw200-single-full-flash", "2435f4be93a18fe5537a79abd013cf031d26fc660b1cadcb4ed672b89f98cad1"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-36-nt51951-ctrlram-fw200-single-tp-work", "bc8edd4244351592b85564bd1655d2acbfa0379b6541809b7645c77719b60bf6"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-39-nt51951-ctrlram-fw1x-cascade-full-flash", "8fc2e7fc3403d1f47bf9337eacc724a31974352360e84dde6456d93ee0d15318"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-36-nt51951-ctrlram-fw1x-cascade-tp-work", "8fc6d8cb1f8adac03f3e7bbf093e50a878acb2d281654df19453c47b14856be8"),
            ("route-7-nt51951-16-customized-merge-14-not-applicable-7-generic", "ef6ea413a3b700d7c4beb835155d050ad08c28b133df3926715ad7a4fa4afea0"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", "5278abd21029df071cbcc492acbc31d4f3652ad759cba39489e01d8503e4dfc4"),
            ("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", "63a2fbb28bd6a30abd846ea24581fcced9dbbf590080734f282b433ed5916591"),
            ("route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k", "e7b01c7375aa8a55d456cb76424ef3bb5850452c4f26b8edd37baec846c67f5d"),
            ("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k", "9699a4c4b1bcf89087cde693cf001e8464b80f421eb6ae2835743944977e57d1"),
            ("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k", "86a093d83b356c957bfc6bc23ccc7bbed6c6af7f38dae9bf970d684998649ab0"),
            ("route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k", "183d076a18141e2bd1f9401cf38e225dd87c2ce3127439780f3652773d782a65"),
            ("route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k", "4ba60067c848d7940492a9141c5fae98c4f907af81544e156eb011f7683018bc"),
            ("route-7-nt51950-15-ctrlram-replace-4-1-ic-21-nt51950-ab-merge-512k", "2ceaa61d49803005b82627890496038d865693cb45d0eb3d51b56004cfa7aa96"),
            ("route-7-nt51950-15-ctrlram-replace-4-2-ic-22-nt51950-ab-merge-1024k", "6c35e8fb8fd1a4a1e66f534e2c2e2e9ac1bd46286a8cd69b7c6ce1bab4fd2197"),
            ("route-7-nt51951-15-ctrlram-replace-4-1-ic-22-nt51951-ab-merge-1024k", "bad0dc4a8fb0a8a7c05849b5b6c7d8265f66214b8a57dd8dee48868ed96309db"),
            ("route-7-nt51951-15-ctrlram-replace-4-2-ic-22-nt51951-ab-merge-1024k", "2f8aaeaadf8e283c778cba31352e6342d77282fc12c5ccc23cfabcc37e4bd9b5"),
        ];
        return rows.ToFrozenDictionary(
            static row => row.Key,
            static row => row.Sha256,
            StringComparer.Ordinal);
    }
}
