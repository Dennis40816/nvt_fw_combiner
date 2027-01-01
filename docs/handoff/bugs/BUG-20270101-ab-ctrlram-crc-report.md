# BUG-20270101-ab-ctrlram-crc-report: AB CtrlRAM differences cite the bank copy for processor writes

Status: fixed
Severity: P2
Found: 2027-01-01, Codex GPT-6, confirming the audit on fix/1.3.x/ab-ctrlram-crc-report@82a3915d90ea
Where: src/NvtFwCombiner.Application/Composition/CompositionRunService.OutputDifferenceExpectations.cs:14-19
Observed: The report skips bank workspaces and counts the entire published bank as replacement data.
Expected: The report should attribute each changed range to its replacement or postbuild operation in final output coordinates.
Evidence: RuntimeReferenceCompilationProof.Banks.cs:89-110 binds each local operation to its workspace before publication. The previous output-only filter leaves only the publish copy for those bytes.
Owner: Codex, fix/1.3.x/ab-ctrlram-crc-report
Resolution: The report projects bank-local expectations using the compiled output placement. AbCtrlRamReportSeparatesBankReplacementFromPostbuildCrc covers adjacent replacement and processor bytes in B. The Application tests passed on 2027-01-01.
