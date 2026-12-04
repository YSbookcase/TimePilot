# Current-First Foreground Import

This is the foreground analysis policy for a separate future import mode. It is
not the backup-priority keep-later restore in #346. The core analyzer receives
foreground intervals and resolved app keys and never accesses SQLite itself.

- Current data always wins. Compare the complete candidate with all current
  foreground intervals. Touching endpoints (`end == start`) are not overlap.
- Default: only fully disjoint backup rows are added. Optional same-app edge
  mode: after confirming that every overlapping current row belongs to the same
  app, return only the candidate pieces outside the earliest and latest overlap.
  Never fill gaps between those overlaps and never join two rows into one session.
- Any different or unresolved overlapping current app rules out the whole backup
  row, including its otherwise free edges. An unresolved backup identity is also
  not imported. Mutually overlapping backup rows are reported rather than picking
  a winner. Nonpositive candidate intervals are reported as ineligible.
- Returned segments describe time bounds only, not credited active duration.
  A future writer must preserve provenance, validate timestamp/duration payloads,
  and bind analysis to fresh input evidence before writing.

## Read-Only Preview

File > Restore backup > choose ZIP > Preview backup record import. The app keeps
recording and captures the current DB through the SQLite backup API. It opens
only the captured DBs for analysis. The checkbox switches between precomputed
plans; the table shows the original and candidate intervals, reason and counts,
with All / Can be added / Excluded filters. The window has no Apply button.

Same-name apps match only when both paths are present and agree. A same-name
path difference or missing path stays unresolved; backup-only names are distinct
candidates. A backup row must have a valid closed interval. For an unfinished
current row, a valid last observation bounds the known span in this preview;
without one, the span through the snapshot observation time is treated as unknown
occupation instead of something the backup can overwrite. This is not approval
to apply to a live DB.

Runtime, idle, and point events need separate overlap and reference rules.
Database writes, manual identity choices, and Community/Pro availability for
actual import remain separate. See [restore policy](RESTORE_MERGE_POLICY.ko.md).
