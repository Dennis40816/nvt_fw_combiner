// The report pagers and lists use the Core collections without per-file imports (item 87).
global using Nvt.Core.ReportList;
// Imported reports record all three coordinates independently, including the exclusive end.
global using ReportRange = (long Start, long EndExclusive, long Length);
