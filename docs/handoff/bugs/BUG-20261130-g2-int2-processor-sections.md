# BUG-20261130-g2-int2-processor-sections: Host sections are admitted before IC authority narrowing

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex session, lane nfc-g2-int2, feature/1.3.0/g2-src@ed9e3b57b.
Where: src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.Processors.cs:48 at the base.
Observed: NT51950/NT51951 cascade and cascade bank Replace reject a host NF write section before narrowing.
Expected: The shared narrower admits diagnostic sections against final declared write authority, as the product compiler does.
Evidence: Host route log reports InvalidCompilation; git blame identifies the argument added in 89d19b56a, not the staged-source removal in ed9e3b57b. The catalog includes independent NF while the cascade stage excludes it.
Owner: nfc-g2-int2 primary writer; host owns build, tests and review.
Resolution: Local patch defers sections to NarrowRuleProcessorAuthority for mapped CtrlRAM plans. Domain containment and final write authority remain enforced. C# verification is pending.
