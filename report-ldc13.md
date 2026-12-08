# ldc13 本地報告

基準：`5efc638eb9b22182fe1b22c0498e30e98fa7994f`；程式碼提交：`eb4447d82`。R3；角色：firmware-owner。尚未整合／推送／發布；capability pins 與最後 C# 回歸尚未閉合，不能視為整合就緒。

|tag|exit／計數|秒／log|
|---|---|---|
|ldc13-1|restore=0、format=0、build=1；未執行測試|205.9；ldc13-1-build.txt|
|ldc13-2|format/build=0；ProfileContract=67/67、Application=152/152、Bootstrap=0/8（exit=1）|306.7；ldc13-2-{project}.txt|
|ldc13-3|format/build/Bootstrap=0；8/8，含116筆generator輸出|186.1；ldc13-3-Bootstrap.txt|
|ldc13-pin4|diag format/build/Bootstrap=0、1/1；wrapper=1，後續四專案未執行|198.5；ldc13-pin4-diag-Bootstrap.txt|
|ldc13-python1|exit=1；1158過／9失敗|1420.6；ldc13-python1.txt|
|ldc13-python2|exit=1；59過／5失敗|325.8；ldc13-python2.txt|
|ldc13-python3|exit=0；64/64；含所有先前失敗方法；receipt check=0|293.3；ldc13-python3.txt|
|ldc13-final-format|exit=0；全solution whitespace|約30；ldc13-final-format-whole.txt|
|ldc13-ownership、ldc13-size、ldc13-format|exit=0；ownership通過、size=36/36、全solution whitespace通過|60.3＋format約49；同tag日誌|

**設計／owner search**：extend-owner：`IcRuleBinder.IntegrityLayout`／`ProveEmptyPreservation`、`IcPublishedRouteAdmission`、`CapabilityWorkflowReadinessProjector`、`SelectMapBoundCandidates`；reuse：`ExclusiveMergeByteOracle`、`MatchesMapInputSelection`。單一overlay、最長輸入、FF填值；raw unknown保留，effective preserve只列已選來源，不宣稱CRC正確／LDC版本。512K無LDC的DirectGolden保留；選LDC的run evidence為SyntheticOracle，所有SyntheticOracle仍未認證。

Searched: `git grep -n -E "IcRuleBinder|IcPublishedRouteAdmission|CapabilityWorkflowReadinessProjector|CapabilityRunSummary" -- tests/...`；`rg "ExclusiveMergeByteOracle" tests/...`；`rg "MatchesMapInputSelection|Default.*Selection" src/...`；`rg "GeneratePublishedV2PlanFingerprintRows" tests/...`。結果為上述既有owner及現有pin generators；disposition：reuse／extend-owner，未新增語意路徑。

**各檔變更**（路徑相對worktree）：

|檔案|變更|
|---|---|
|`docs/adr/0090-nt51951-separate-ldc-slot.md`|同步已決規則與三項未決；維持Proposed。|
|`docs/contracts/composition-report-v1.md`|同步合成證據及selected-LDC未認證契約。|
|`profiles/ic-files/catalog/routes-nt51951-part1.yaml`|三條Standard增加selected-LDC、trace、完整plan pin。|
|`profiles/ic-files/ic-files.lock.yaml`|既有formatter重算三個source hashes。|
|`profiles/ic-files/ic/nt51951.yaml`|256K加入optional LDC；共用rule／contract；preserve列LDC。|
|`profiles/ic-files/rules/standard-merge.yaml`|重用既有LDC plan，補ldc-source view。|
|`scripts/ic_files_integrity.py`|證明optional全檔來源及尺寸無關coverage。|
|`scripts/ic_files_route_declarations.py`|驗證三個新增選擇；投影歷史256K plan identity。|
|`scripts/ic_files_static_trace.py`|追蹤公開optional validation，兼容歷史未選宣告。|
|`src/NvtFwCombiner.Application/Capabilities/CapabilityActionReadiness.cs`|使用共用execution evidence。|
|`src/NvtFwCombiner.Application/Capabilities/CapabilityDisclosure.cs`|共用未認證分類及selected-LDC execution evidence。|
|`src/NvtFwCombiner.Application/Composition/CapabilityRunSummary.cs`|使用共用execution evidence。|
|`src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs`|多個同map選擇交回既有default matcher，避免metadata ambiguity；未重建。|
|`src/NvtFwCombiner.Profiles/IcFiles/IcPublishedRouteAdmission.StaticTrace.cs`|inactive optional validation仍核對宣告。|
|`src/NvtFwCombiner.Profiles/IcFiles/IcRuleBinder.Integrity.Copies.cs`|含optional的不可變overlay proof。|
|`src/NvtFwCombiner.Profiles/IcFiles/IcRuleBinder.Integrity.cs`|effective provenance只列active來源。|
|`tests/NvtFwCombiner.Application.Tests/CompositionRunServiceTests.cs`|SyntheticOracle：verified/false→unverified/true。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcCatalogCompatibilityTests.Integrity.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcCatalogCompatibilityTests.cs`|census 113→116；naming 17→20，新增三個Standard選擇。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcContractProjection.Routes.cs`|census 113→116；naming 17→20，新增三個Standard選擇。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcNamingConsumerTests.cs`|census 113→116；naming 17→20，新增三個Standard選擇。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcPublishedPlanBindingTests.Overlay.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcPublishedPlanFingerprintTests.cs`|既有generator接入獨立LDC比較，116筆；保留其他V2比較。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRouteDeclarationTests.cs`|census 113→116；naming 17→20，新增三個Standard選擇。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonFixture.SelectionIdentity.cs`|區分含LDC的selection key／精確match。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.DpCapacity.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.Ldc.cs`|256K DanglingReference→成功、長度0x5D000；接受尺寸無關規則。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.LdcIntegrity.cs`|selected LDC FingerprintMismatch→獨立宣告pin接受。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.MapBoundPublication.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.StandardMerge5195x.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.cs`|依已決新選擇接通獨立比較，保留無LDC及拒絕斷言。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteInventoryTests.cs`|census 113→116；naming 17→20，新增三個Standard選擇。|
|`tests/NvtFwCombiner.Bootstrap.Tests/SavedRuleCliCommandTests.ParentIdentity.cs`|generator tree digest更新。|
|`tests/NvtFwCombiner.ProfileContract.Tests/IcFiles/IcIntegrityPreservationTests.StandardMerge5195x.cs`|selected LDC unknown→preserve；raw unknown不變。|
|`tests/scripts/test_ic_files_disclosure.py`|保留全部assertions，依已決規則核對trace／來源／256K plan。|
|`tests/scripts/test_ic_files_integrity_standard_merge.py`|保留全部assertions，依已決規則核對trace／來源／256K plan。|
|`tests/scripts/test_ic_files_route_declarations.py`|保留全部assertions，依已決規則核對trace／來源／256K plan。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.LdcDisclosure.cs`|未認證save/load、保留舊route evidence、metadata default回歸；未執行。|
|`tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.LdcIndependent.cs`|完整oracle／長度／三來源同值警告／異值原子拒絕／未參與區域。|

**完整pin差異**：由`ic_files.py fmt`、既有plan generator＋`apply_ic_plan_fingerprints.py --replace-stale`、`build_receipt.py`產生；未改expected firmware byte。既有無LDC plan pins全數不變。receipt為83個檔案，source-only hash證據。

|pin／原因|舊值|新值|
|---|---|---|
|lock `catalog/routes-nt51951-part1.yaml`：宣告變更|`f55b3bcf80240e6fac71cf1763c03e27cebda85de3b75758044841e8bb3a7775`|`81ead0117bf1cbe2937635cb29683a8611c0887623a8d9ac1a37ab0ca418aeda`|
|lock `ic/nt51951.yaml`：宣告變更|`de8d40edf261f51cc86f501f46fb8e5aff2638f1d38821f0f574cb892c977653`|`8230980f3e5a86951e821def987a1d97ad5db2e06c3bff74c293b5a9d879213c`|
|lock `rules/standard-merge.yaml`：宣告變更|`9425903a36d3a25eba97ca0a3754a91b0d8a6cec94a5057d3db6c140c87b8d1c`|`c9f147231584788516762b2cd68d4777ea9c1335fd33bc7010e98f0e6a016e1f`|
|plan `nt51951-standard-merge-1024k`＋LDC：獨立比較|`未宣告`|`0a92f0bb4f56c6b76f62dce1778d1f2759e7cb1bd95aa449fc3ea6959f663b04`|
|plan `nt51951-standard-merge-256k`＋LDC：獨立比較|`未宣告`|`3b27613ef8d72ffaf9a54af8bf685f441803f543509e9ee8160c0a1327833a39`|
|plan `nt51951-standard-merge-512k`＋LDC：獨立比較|`未宣告`|`8093950e066f045bbaa8ed976dc02716d4e72a1f9aebb39543b3a01a57e2af04`|
|tree／ParentIdentity：source union|`4bb55630544a535c64913ce0eb0f202639eb3e41fcd44b40ef9b121a20c878d2`|`0b1e0b3f00766db52ac64357ee1b98d9ee60e213e632baa311e7b8310c0ed4c3`|
|receipt SHA256：source union|`6cb05e97f829e25d5b2392d03a3c219d0485cec8a0077d31e089c63cead37750`|`cf9a5693952252be36e59f300612bdb16d58a95cf5378c15e5231a8b3e611762`|
|unit `NT51917`：共用rule依賴|`c9810266c09a73a23f3db6e3baeeb3548748bed2c7de73fc2d26804be8be12ce`|`820bc087666e1a7f06bab97d05242301d937e8564aa5076feac06324fabef5e9`|
|unit `NT51919`：共用rule依賴|`d79debd56e8edcce5e9f5e4ee9f82604877795c8717eabd7dcc12553635c38c6`|`acc2391301cb2adcfeb391b15a91cdec3909849c3d80cf0b7f8660fbde610152`|
|unit `NT51923`：共用rule依賴|`70ce14bd31490c2dcb512226e553a960e7cc72e2c91a16c618839fd2b7bc0d38`|`ba5702e85b787eb3a468423ac5f40b9445615452365113d7592be806e6e03b0e`|
|unit `NT51925`：共用rule依賴|`84b96b6e25193d8591af736ba87eb075803997608b21fc945cb37529c3e2d8ce`|`63aa4fbdb031421f8f3497b528aff84b071eea721ddb9c528405f4de9a32eb61`|
|unit `NT51926`：共用rule依賴|`c6c4ccb085287adb7d420262c2f9e0d2f26c7f181f3caee9cd5347be8ccf929e`|`1b75b6c941c2549967bd38621bc0709f8cb11db0a5340439f12a2215c625be62`|
|unit `NT51927`：共用rule依賴|`d27ed48c49e1a938b75ce97322eb7aabe53b824443d8dff6489409e12541417e`|`bfe65351fc5c8db6cd0443298b11d7f0c9863c3844f75d752a38d44e4bae4da3`|
|unit `NT51928`：共用rule依賴|`1f5665da8db3b86a430e68f1c03bc202214d1dee0c905a1122b9be4f4cc430a3`|`6ecf75b1bee0b94e1cfacd484c02265fbb4d825c89c75af825b544b5cdf135a3`|
|unit `NT51929`：共用rule依賴|`d79debd56e8edcce5e9f5e4ee9f82604877795c8717eabd7dcc12553635c38c6`|`acc2391301cb2adcfeb391b15a91cdec3909849c3d80cf0b7f8660fbde610152`|
|unit `NT51932`：共用rule依賴|`d79debd56e8edcce5e9f5e4ee9f82604877795c8717eabd7dcc12553635c38c6`|`acc2391301cb2adcfeb391b15a91cdec3909849c3d80cf0b7f8660fbde610152`|
|unit `NT51950`：共用rule依賴|`b911ff1e84a4f23b87ebb4963cab89e30bc5f1192166cd952539e4c8a00cfd55`|`31dc6505dd338201d123964259b12dafe7bba7b0c81ca27e75547d906dee5830`|
|unit `NT51951`：共用rule依賴|`d43614d39d9d879453c3eaf34b5f9e7c875eb75428a38345a41d1213c04d51f2`|`02d43a6dc952756abf05a1b3757c1333f3cce7f72868ce9ad49f586cf82cc613`|

**Capability pins尚未更新**：rx-pinned的六條NT51951 CtrlRAM publication回傳`capability.route.ambiguous`，generator拒絕不完整重綁，所有暫時pin已還原。根因與最小default-selection修正見上；正式policy、loader及其followers未變。禁止手補／部分宣稱通過。

**每條route的完成條件**：Standard 256/512/1024K原始compiler完整oracle已過；公開selected-LDC plan pin／runtime binding及report往返仍須host執行；六條CtrlRAM需重建確認metadata預設無LDC，再產生全部capability pins。AB保持既有selected-LDC拒絕；此lane不實作AB。

**命令**：`rx-narrow.ps1 -Name ic-ldc13 -Build -WorkTree -Tag ldc13-1/2 -Minutes 35`：ProfileContract=`IcIntegrityPreservationTests`；Application=`CompositionRunServiceTests|CanonicalCapabilityCatalogTests`；Bootstrap=`LdcIndependentOracleComparesFullOutputAndAtomicOverlaps|LdcStandard256SelectionExtendsOutput|GeneratePublishedV2PlanFingerprintRows`。同Bootstrap filter：`ldc13-3 -Minutes 10`。`rx-pinned.ps1 -Name ic-ldc13 -Tag ldc13-pin4 -Minutes 20`的四專案filter完整列於下方；未開始後續suite。Python1：`pytest test_ic_files*.py test_apply_ic_plan_fingerprints.py test_ic_build_receipt.py test_code_size_policy.py -q -p no:cacheprovider`；Python2/3僅重跑失敗方法及Standard integrity；Python3基於已提交source，64例全過。另執行`validate_repository.py --evaluated-source-ownership-only`、`pytest tests/scripts/test_code_size_policy.py`、`format-whole.ps1`。全部經slots；Python無NFC_TESTDATA_ROOT。

**未決／未跑**：owner仍需確認preserve採用條件、AB特殊格式邊界、selection級認證保留方式。目前採最小預設，保留原始證據與AB拒絕。未跑全repository validator（禁止讀取agent資料夾）、全comparison classes、全solution build、完整Golden、UI；最後C#修正及新增census／public disclosure測試尚未重建。歷史V2 contract/naming parity對新增LDC選擇仍需host審查，不能以synthetic pass冒稱V2 parity。未啟動subagent／nested review。


Host補驗（需新增執行額度，並重新產生完整capability pins）：
```powershell
rx-pinned.ps1 -Name ic-ldc13 -Tag ldc13-host -Minutes 20 -Spec 'Application=FullyQualifiedName~CompositionRunServiceTests|FullyQualifiedName~CanonicalCapabilityCatalogTests|FullyQualifiedName~CapabilityActionReadinessTests|FullyQualifiedName~MemoryLayoutProjector;ProfileContract=FullyQualifiedName~IcIntegrityPreservationTests|FullyQualifiedName~IcRuleCompilerTests|FullyQualifiedName~IcRuleSelectorTests|FullyQualifiedName~IcFileTreeLoaderTests|FullyQualifiedName~IcContractProjectorTests;Bootstrap=FullyQualifiedName~Ldc|FullyQualifiedName~IcPublishedPlanBindingTests|FullyQualifiedName~EveryDeclaredPlanFingerprintEqualsCurrentV2Product|FullyQualifiedName~StandardMergeDpCapacityRouteMatchesExistingPlan|FullyQualifiedName~StandardMerge5195xEnvelopeRejectsMissingOrWrongTemplatePin|FullyQualifiedName~EveryMapBoundRouteCompilesThroughDynamicAdapter|FullyQualifiedName~GeneralMergeParentIdentityMatchesIndependentDeclarationPins|FullyQualifiedName~FormatVariantsRetainExactCandidatePublication;Infrastructure=FullyQualifiedName~BuiltInCanonicalCapabilityPolicyTests'
```
同一Spec曾交給`ldc13-pin4`，因重綁失敗未執行。先前版本比較使用未提交HEAD，新宣告佔據前30筆差異；提交後保留原assertions重跑，兩個注入invocation差異的案例皆通過。LDC comparison保留無LDC產品作為naming／contract差異的expected side；bytes仍只對獨立oracle比較，不抹除contract差異。

Duplication: copies added 0, copies removed 0；overlay、byte oracle、disclosure、input-default matcher。
新增的副本：0。
消掉的副本：0。
