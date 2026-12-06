ldcb1-2：format/build/Architecture/ProfileContract/Bootstrap exit 0；306 秒；2/41/144 passed，無 skip。ldcb1-python2：exit 0，319 秒，80 passed；receipt/fmt exit 0。ldcb1whole：exit 0，與上一批合計 381 秒。均為窄測，非完整套件通過。

R3／firmware-owner。已完成本機後端與驗證；待 host 審查，未整合、推送或發布。共四次 .NET build/test：ldcb1-1、ldcb1-pin1-diag、ldcb1-pin1、ldcb1-2。

Owner／disposition：extend-owner IcStep／IcRuleBinder／IcRuleCompiler，reuse ExclusiveMergeSlot／CompositionEngine／ExclusiveMergeByteOracle。optional-input 缺席證明歸 IcRuleSelector 共用，沒有第二個 planner 或 engine。

逐檔（Profiles 檔案均在 src/NvtFwCombiner.Profiles/IcFiles）：

- profiles/ic-files/rules/ab-merge.nt51951.yaml：兩個 LDC copy 改為單份全檔 overlay；保留無 LDC 分支及 TPB relocation。
- ic/nt51951.yaml：移除 ldc-b-code 投影；schema/rule.schema.json：新增 at；ic-files.lock.yaml：generator 更新兩筆 hash（皆在 profiles/ic-files）。
- IcRuleModel.cs：placement 宣告；IcRuleBinder.cs：綁定 at；IcRuleCompiler.Overlay.cs：來源／目的座標、工作空間及等長邊界；IcFileTreeLoader.References.cs：placement space 引用。
- IcRuleInputGeometry.cs：Dummy 保留 bank 容量下限；IcRuleCompiler.cs、IcSourceContracts.cs：共用輸出長度。
- IcRuleSelector.OptionalInputs.cs：共用缺席證明；IcPublishedRouteAdmission.StaticTrace.cs、IcRuleCompiler.OmittedSeeds.cs：重用；IcRuleBinder.Integrity.Copies.cs：拒絕未證明的搬移 preserve。
- scripts/ic_files_integrity.py：沿用 AB audit，搬移不借用 Standard preserve；ic_files_integrity_copies.py：逐項驗證 overlay；ic_files_static_trace.py：複合條件缺席證明。
- Bootstrap/IcRuleRouteComparisonTests.LdcAb.cs：完整獨立 oracle、processor 前後、精確寫入、警告／拒絕／短檔／無 LDC；ProfileContract/IcRuleOverlayTests.Placement.cs：placement 正負例。沿用原 csproj。
- Bootstrap/SavedRuleCliCommandTests.ParentIdentity.cs：生成 digest 常數；tests/scripts/test_ic_files_integrity_ldc.py：copy 負例改為 overlay，新增缺席證明負例；本報告。

Normal／Dummy 含 LDC 均通過完整合成輸出比較，FF 空值、同值警告、異值空輸出、長尾與短檔拒絕。processor 僅可寫 ab-combiner-work 的 [0x8A100,0x8A104)、[0x8A110,0x8A114)、[0x8A130,0x8A134)。無 LDC 保留既有 AB 期待。Desay＋LDC 仍 typed refusal。raw integrity 保留 unknown；公開 selected-LDC admission 與「未認證」呈現屬後續 commit，尚未宣稱產品認證。

Pins／期待（generator：ic_files.py fmt、build_receipt.py）：

| 項目 | 舊值 → 新值 | 原因 |
|---|---|---|
| IC lock | de8d40edf261f51cc86f501f46fb8e5aff2638f1d38821f0f574cb892c977653 → ae8482523c396a2be941be0c37c9ce72fb2c17134712d9500a1d5e98d31aaf01 | 移除 B 投影 |
| rule lock | ce74d792053a3b1d10477279c24bd301846cee4cbb37a97b985ec3be86cebc2a → 23cade4871131e5f902c8810e2c94e8fdd15c96d9cd5cd341230d0663ffc9e97 | 單份 overlay |
| TreeDigest／常數 | 4bb55630544a535c64913ce0eb0f202639eb3e41fcd44b40ef9b121a20c878d2 → 52f58a25017bad71df9f0a4a10dd0f59b4c8b5768640040757e42605e116285d | H3 source union |
| receipt SHA | 6cb05e97f829e25d5b2392d03a3c219d0485cec8a0077d31e089c63cead37750 → 4a0244e26de7f1c2945a516c0a0d0521403be31bab7f1511b338e115bdda017f | 再生成 |

暫時 capability pins 67 筆及所有引用已還原；逐筆舊新值見測試區 ldcb1-temporary-pin-deltas.md。未保留 policy、manifest、recipes 或 loader pin 變更。無既有 firmware expected byte 改動。新增 Dummy audit 期待由整個 image 修正為output-image 實際來源聯集 [0,0x5D000)∪[0x8A000,0xB7000)；Python operation count 12→11、copy 診斷→overlay，直接依本規則。

完整命令見測試區 ldcb1-commands.txt；log 皆在 ic-ldcb1 測試目錄。ldcb1-1（128 秒）：restore/format 0、build 1（CA1854，已修）；測試 0。ldcb1-pin1（含等待 1789 秒）：diag 1 passed，Architecture 31 passed，ProfileContract 314 passed/4 failed，Bootstrap 208 passed/1 failed/1 skipped；對應 -diag-Bootstrap.txt／-Architecture.txt／-ProfileContract.txt／-Bootstrap.txt。五個失敗皆為新增 fixture/audit，ldcb1-2 已重驗。ldcb1-python.txt：1146 passed/3 failed，1485 秒，超出原估 10 分鐘；三個 structure 失敗已由 python2 重驗。ldcb1-ownership.txt：evaluated-source-ownership-only exit 0；code-size 測試已通過。最終 -2 各專案 log、python2.txt、whole-whole.txt 對應首行結果。

未跑：完整 repository validator（禁止目錄）、完整 comparison classes、真實 Combiner／Golden／硬體／畫面。後續堆疊須重算 lock/pins。沒有下載、修改 Presentation 或既有 built-in JSON。

Searched: git grep -l -E 'IcRuleCompiler|IcRuleBinder|IcStep|IcRuleInputGeometry|IcSourceContracts' -- 'tests/**/*.cs'，結果存 ldcb1-owner-consumers.txt；rg 'OverlaySources|ExclusiveMergeSlot|LongestInput' 命中既有 compiler／geometry；rg 'AssertUnpublishedAbLdcRefusal|AbEnvelopeRequest|TransportPlan' 命中既有 fixture；已讀 concept-owners。Duplication: copies added 0, copies removed 1；optional-input 判斷 2→1；LDC copy 投影 2→0，由精確 writer count 測試保護。

新增的副本：0。
消掉的副本：1 組重複判斷、2 個 LDC copy 投影。
